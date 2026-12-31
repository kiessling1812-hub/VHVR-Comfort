// VHVR Comfort: small comfort fixes for the Valheim VR mod (VHVR). Each feature has its own switch
// ("Enabled" in its section of the config file); switched off, it leaves VHVR and the game as they were.
// 1. Steady pointer: the laser cursor holds still while the hand is nearly still, and a trigger click lands
//    where the cursor was when the trigger started to move, not where pulling it tilted the controller.
// 2. Steady bow: while the bow hand's grip is held, the aim is smoothed, for long shots without the shaking.
// 3. Bigger radial menus: the weapon and quick action circles and their icons are bigger, easier to hit.
// 4. Firm right stick: crouch (down) and run (up) need a firm, nearly straight push, so turning does not trigger them.
// 5. Map zoom fix: zooming the map with grip + stick up/down no longer crouches the character.
// 6. VR inventory layout: the inventory window fits the VR panel, the split-stack dialog stays on screen,
//    and a stick sets the amount to split.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace VhvrComfort
{
    public enum BowActivation { Grip, Always }

    [BepInPlugin(Guid, "VHVR Comfort", "0.3.0")]
    [BepInDependency(VrModGuid, BepInDependency.DependencyFlags.HardDependency)]
    public class VhvrComfortPlugin : BaseUnityPlugin
    {
        public const string Guid = "volz.vhvr.comfort";
        public const string VrModGuid = "org.bepinex.plugins.valheimvrmod";

        // BepInEx writes sections in alphabetical order: the numbers keep them in this order
        private const string SPointer = "1. Steady pointer";
        private const string SBow = "2. Steady bow";
        private const string SMenu = "3. Bigger radial menus";
        private const string SStick = "4. Firm right stick";
        private const string SZoom = "5. Map zoom fix";
        private const string SInventory = "6. VR inventory layout";

        // after a pause this long (pointer off the panel, bow not drawn) smoothing starts fresh from the hand
        internal const float ResetAfterPause = 0.25f;

        internal static ConfigEntry<bool> PointerOn;
        internal static ConfigEntry<float> PointerMinCutoff;
        internal static ConfigEntry<float> PointerBeta;
        internal static ConfigEntry<float> PointerTriggerStart;
        internal static ConfigEntry<float> PointerClickHold;
        internal static ConfigEntry<float> PointerJumpPixels;

        internal static ConfigEntry<bool> BowOn;
        internal static ConfigEntry<BowActivation> BowMode;
        internal static ConfigEntry<float> BowSmoothingTime;

        internal static ConfigEntry<bool> MenuOn;
        internal static ConfigEntry<float> MenuScale;

        internal static ConfigEntry<bool> StickOn;
        internal static ConfigEntry<bool> StickCrouch;
        internal static ConfigEntry<bool> StickRun;
        internal static ConfigEntry<float> StickThreshold;
        internal static ConfigEntry<float> StickMaxAngle;

        internal static ConfigEntry<bool> ZoomFixOn;

        internal static ConfigEntry<bool> InventoryOn;
        internal static ConfigEntry<float> InvScale;
        internal static ConfigEntry<float> InvShiftX;
        internal static ConfigEntry<float> InvShiftDown;
        internal static ConfigEntry<float> InvGather;
        internal static ConfigEntry<bool> SplitStick;
        internal static ConfigEntry<int> SplitBigStep;

        private FileSystemWatcher _watcher;
        private volatile bool _reloadPending;

        private void Awake()
        {
            PointerOn = Config.Bind(SPointer, "Enabled", true,
                "Laser pointer: steady cursor, click where you aimed, click held on the pressed item.");
            PointerMinCutoff = Config.Bind(SPointer, "MinCutoff", 1.0f,
                new ConfigDescription("Cursor steadiness while the hand is nearly still (Hz). Lower = steadier, " +
                    "higher = more direct. 0 = no smoothing.", new AcceptableValueRange<float>(0f, 10f)));
            PointerBeta = Config.Bind(SPointer, "SpeedResponse", 0.01f,
                new ConfigDescription("How quickly smoothing fades as the hand moves faster. Higher = less lag on fast " +
                    "moves, but more shake gets through.", new AcceptableValueRange<float>(0f, 0.1f)));
            PointerTriggerStart = Config.Bind(SPointer, "TriggerStart", 0.05f,
                new ConfigDescription("How far the trigger must move (0 = released, 1 = fully pulled) to count as the start " +
                    "of a click. The click lands where the cursor was at that moment, undoing the tilt of pulling the trigger. " +
                    "0 = off. (If the trigger cannot be read, e.g. on the SteamVR runtime, the cursor goes back 0.1 s instead.)",
                    new AcceptableValueRange<float>(0f, 0.5f)));
            PointerClickHold = Config.Bind(SPointer, "ClickHoldPixels", 60f,
                new ConfigDescription("While the trigger is held, the cursor stays where it was pressed, so the release " +
                    "lands on the same menu item and the click counts. Moving the hand further than this (UI pixels) " +
                    "lets it follow again. 0 = off.", new AcceptableValueRange<float>(0f, 300f)));
            PointerJumpPixels = Config.Bind(SPointer, "JumpPixels", 250f,
                "A cursor move larger than this (UI pixels) in one step is taken at once, without smoothing.");

            BowOn = Config.Bind(SBow, "Enabled", true,
                "Smoothed bow aim: the shot does not follow the shaking of the hands.");
            BowMode = Config.Bind(SBow, "Activation", BowActivation.Grip,
                "Grip = smoothed only while the grip of the bow hand is held (without its trigger), so you choose when. " +
                "Always = smoothed whenever you draw. Either way, grip + trigger on the bow hand stays VHVR's own " +
                "\"aim with the bow hand only\".");
            BowSmoothingTime = Config.Bind(SBow, "SmoothingTime", 0.15f,
                new ConfigDescription("Seconds the bow's aim lags behind the hands while the grip is held. Higher = steadier, " +
                    "but slower to swing onto a new target.", new AcceptableValueRange<float>(0.01f, 1f)));

            MenuOn = Config.Bind(SMenu, "Enabled", true,
                "Bigger radial quick menus (weapons and quick actions): the circle and its icons.");
            MenuScale = Config.Bind(SMenu, "Scale", 1.3f,
                new ConfigDescription("Size of the radial menus; 1 = VHVR's own size.", new AcceptableValueRange<float>(0.5f, 2.5f)));

            StickOn = Config.Bind(SStick, "Enabled", true,
                "Crouch (right stick down) and run (right stick up) only on a firm, nearly straight push, " +
                "so turning with the stick does not crouch or run by accident. VHVR's own threshold is 0.25 and has no setting.");
            StickCrouch = Config.Bind(SStick, "Crouch", true, "Firm push needed for crouch (stick down).");
            StickRun = Config.Bind(SStick, "Run", true, "Firm push needed for run (stick up).");
            StickThreshold = Config.Bind(SStick, "Threshold", 0.8f,
                new ConfigDescription("How far the stick must be pushed: 0 = centre, 1 = all the way.",
                    new AcceptableValueRange<float>(0.25f, 1f)));
            StickMaxAngle = Config.Bind(SStick, "MaxAngle", 30f,
                new ConfigDescription("Degrees the push may lean sideways from straight down (or up) and still count.",
                    new AcceptableValueRange<float>(5f, 90f)));

            ZoomFixOn = Config.Bind(SZoom, "Enabled", true,
                "Zooming the map with grip + right stick down no longer crouches the character " +
                "(VHVR reads the same stick push as both).");

            InventoryOn = Config.Bind(SInventory, "Enabled", true,
                "The inventory window is resized and moved so nothing is cut off on the VR panel, and the split-stack " +
                "dialog is kept on screen.");
            InvScale = Config.Bind(SInventory, "Scale", 1.12f, "Size of the inventory window (1 = as in the game).");
            InvShiftX = Config.Bind(SInventory, "ShiftX", -130f,
                "Moves the whole window right by this many UI pixels (negative = left).");
            InvShiftDown = Config.Bind(SInventory, "ShiftDown", 100f,
                "Moves the whole window down by this many UI pixels (negative = up).");
            InvGather = Config.Bind(SInventory, "Gather", 560f,
                "Moves the left part (inventory) and the right part (crafting, skills...) this many UI pixels towards each other.");
            SplitStick = Config.Bind(SInventory, "SplitStick", true,
                "In the split-stack dialog a controller stick (either hand) sets the amount: left/right = 1 less/more, " +
                "down/up = BigStep less/more, hold to repeat; the character stays put meanwhile. On controllers with a " +
                "touchpad (HTC Vive) a thumb resting on the pad edge may change the amount: switch it off there.");
            SplitBigStep = Config.Bind(SInventory, "BigStep", 10,
                new ConfigDescription("Items per stick push up or down in the split-stack dialog.",
                    new AcceptableValueRange<int>(1, 1000)));

            var harmony = new Harmony(Guid);
            PointerPatch.Apply(harmony, Logger);
            BowPatch.Apply(harmony, Logger);
            QuickMenuPatch.Apply(harmony, Logger);
            StickPatch.Apply(harmony, Logger);
            harmony.PatchAll(typeof(NoCrouchWhileZoomPatch));
            harmony.PatchAll(typeof(InventoryPatch));
            harmony.PatchAll(typeof(SplitStickBlockPatch));

            // edits in r2modman's Config editor apply without restarting the game
            _watcher = new FileSystemWatcher(Path.GetDirectoryName(Config.ConfigFilePath), Path.GetFileName(Config.ConfigFilePath));
            _watcher.Changed += (s, e) => _reloadPending = true;
            _watcher.EnableRaisingEvents = true;
        }

        private void Update()
        {
            if (_reloadPending)
            {
                _reloadPending = false;
                try { Config.Reload(); Logger.LogInfo("Config reloaded"); }
                catch (System.Exception e) { Logger.LogWarning("Config reload failed: " + e.Message); }
            }
        }

        private void LateUpdate()
        {
            InventoryPatch.AfterAnimation();
            SplitHelper.Update();
        }
    }

    // VHVR's input actions, found by name (VRInputActions.valheim_X.GetState(source)).
    internal static class VrInput
    {
        private static System.Type _actions;
        private static MethodInfo _getState;
        private static object[] _any;

        internal static object Action(string name)
        {
            if (_actions == null)
            {
                _actions = AccessTools.TypeByName("ValheimVRMod.VRCore.Backends.VRInputActions");
            }
            var prop = _actions == null ? null : AccessTools.Property(_actions, name);
            return prop?.GetValue(null, null);
        }

        internal static bool Held(object action, object source)
        {
            if (action == null)
            {
                return false;   // input not up yet
            }
            if (_getState == null)
            {
                _getState = action.GetType().GetMethods().FirstOrDefault(m => m.Name == "GetState" && m.GetParameters().Length == 1);
            }
            return _getState != null && (bool)_getState.Invoke(action, new[] { source });
        }

        internal static object Any
        {
            get
            {
                if (_any == null)
                {
                    var source = AccessTools.TypeByName("ValheimVRMod.VRCore.Backends.VRInputSource");
                    _any = new[] { source == null ? null : System.Enum.ToObject(source, 0) };   // VRInputSource.Any
                }
                return _any[0];
            }
        }
    }
}

namespace VhvrComfort
{
    // 1. Laser: VHVR places the UI cursor in VRGUI.UpdateCursorPosition (SoftwareCursor.simulatedMousePosition,
    // internal classes, hence reflection). Every move it makes goes through a One Euro filter here: strong smoothing
    // while the hand is nearly still (the tremor), little while it moves fast (no lag). And when the trigger goes
    // down, the cursor is put back where it was a moment before, since pulling the trigger tilts the controller
    // before VHVR sees the press and starts holding the cursor still.
    internal static class PointerPatch
    {
        private static PropertyInfo _cursor;
        private static FieldInfo _buttonMap;
        private static object _leftButton;
        private static Vector3 _smoothed;
        private static Vector3 _lastRaw;
        private static Vector3 _speed;   // filtered, UI pixels per second
        private static bool _hasSmoothed;
        private static float _lastTime;

        // recent cursor positions, for the click rewind
        private const int HistorySize = 64;
        private static readonly Vector3[] _histPos = new Vector3[HistorySize];
        private static readonly float[] _histTime = new float[HistorySize];
        private static int _histHead;
        private static int _histCount;

        // click hold: from the trigger press to its release the cursor stays at the press point
        private static bool _held;
        private static Vector3 _heldPos;

        // the start of a trigger pull: where the cursor was when the analog trigger first moved
        private const float FallbackRewind = 0.1f;   // seconds, when the trigger cannot be read
        private const float MaxPullTime = 2f;        // a slower "pull" is a finger resting on the trigger
        private static PropertyInfo _activePointer, _leftPointer;
        private static int _trackFrame = -1;
        private static bool _triggerReadable;
        private static bool _pulling;
        private static Vector3 _pullStartPos;
        private static float _pullStartTime;

        internal static void Apply(Harmony harmony, ManualLogSource log)
        {
            var vrgui = AccessTools.TypeByName("ValheimVRMod.VRCore.UI.VRGUI");
            var softwareCursor = AccessTools.TypeByName("ValheimVRMod.VRCore.UI.SoftwareCursor");
            _cursor = softwareCursor == null ? null : AccessTools.Property(softwareCursor, "simulatedMousePosition");
            var update = vrgui == null ? null : AccessTools.Method(vrgui, "UpdateCursorPosition");
            if (update == null || _cursor == null)
            {
                log.LogWarning("VHVR cursor not found (VHVR changed?): steady pointer off");
                return;
            }
            harmony.Patch(update,
                prefix: new HarmonyMethod(typeof(PointerPatch), nameof(Before)),
                postfix: new HarmonyMethod(typeof(PointerPatch), nameof(After)));

            var module = AccessTools.TypeByName("ValheimVRMod.VRCore.UI.VRGUI+VRGUI_InputModule");
            var buttons = module == null ? null : AccessTools.Method(module, "UpdateButtonStates");
            _buttonMap = module == null ? null : AccessTools.Field(module, "lastButtonStateMap");
            var keyType = _buttonMap == null || !_buttonMap.FieldType.IsGenericType
                ? null : _buttonMap.FieldType.GetGenericArguments()[0];
            if (buttons == null || keyType == null || !keyType.IsEnum)
            {
                log.LogWarning("VHVR laser buttons not found (VHVR changed?): click rewind and hold off");
                return;
            }
            _leftButton = System.Enum.ToObject(keyType, 0);   // PointerEventData.InputButton.Left
            var player = AccessTools.TypeByName("ValheimVRMod.VRCore.VRPlayer");
            _activePointer = player == null ? null : AccessTools.Property(player, "activePointer");
            _leftPointer = player == null ? null : AccessTools.Property(player, "leftPointer");
            harmony.Patch(buttons, prefix: new HarmonyMethod(typeof(PointerPatch), nameof(BeforeButtons)));
        }

        private static void Before(out Vector3 __state)
        {
            __state = (Vector3)_cursor.GetValue(null, null);
        }

        private static void After(Vector3 __state)
        {
            if (!VhvrComfortPlugin.PointerOn.Value)
            {
                _held = false;
                _hasSmoothed = false;
                return;
            }
            var raw = (Vector3)_cursor.GetValue(null, null);
            float now = Time.unscaledTime;
            TrackTrigger(__state);
            if (_held)
            {
                if ((raw - _heldPos).magnitude <= VhvrComfortPlugin.PointerClickHold.Value)
                {
                    _cursor.SetValue(null, _heldPos, null);   // trigger still down: stay on the pressed item
                    _smoothed = _lastRaw = _heldPos;
                    _lastTime = now;
                    Remember(now, _heldPos);
                    return;
                }
                _held = false;   // a deliberate move away: follow the hand again
            }
            if (raw == __state)
            {
                Remember(now, raw);   // VHVR kept the cursor still (its click dead zone, or pointing off the panel)
                return;
            }
            float dt = now - _lastTime;
            float minCutoff = VhvrComfortPlugin.PointerMinCutoff.Value;
            if (minCutoff <= 0 || !_hasSmoothed || dt > VhvrComfortPlugin.ResetAfterPause ||
                (raw - _smoothed).magnitude > VhvrComfortPlugin.PointerJumpPixels.Value)
            {
                _smoothed = raw;   // first sample, a pause, or a deliberate jump: no lag
                _speed = Vector3.zero;
            }
            else if (dt > 0)
            {
                // One Euro filter: the cutoff rises with the (filtered) hand speed
                _speed = Vector3.Lerp(_speed, (raw - _lastRaw) / dt, Alpha(1f, dt));
                float cutoff = minCutoff + VhvrComfortPlugin.PointerBeta.Value * _speed.magnitude;
                _smoothed = Vector3.Lerp(_smoothed, raw, Alpha(cutoff, dt));
                _cursor.SetValue(null, _smoothed, null);
            }
            _lastRaw = raw;
            _hasSmoothed = true;
            _lastTime = now;
            Remember(now, _smoothed);
        }

        private static float Alpha(float cutoffHz, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoffHz);
            return 1f / (1f + tau / dt);
        }

        private static void Remember(float time, Vector3 pos)
        {
            _histHead = (_histHead + 1) % HistorySize;
            _histPos[_histHead] = pos;
            _histTime[_histHead] = time;
            if (_histCount < HistorySize) _histCount++;
        }

        // Runs before VHVR turns the trigger into a mouse press; on the press itself the cursor goes back in time.
        private static void BeforeButtons(object __instance, bool leftButtonPressed)
        {
            if (!leftButtonPressed || !VhvrComfortPlugin.PointerOn.Value)
            {
                _held = false;   // released: this frame's release already went out at the held point
                return;
            }
            var map = _buttonMap.GetValue(__instance) as System.Collections.IDictionary;
            if (map == null || !map.Contains(_leftButton) || (bool)map[_leftButton])
            {
                return;   // not a fresh press
            }
            Vector3 current = (Vector3)_cursor.GetValue(null, null);
            TrackTrigger(current);   // a pull from 0 to pressed within one frame starts here
            Rewind(current);
            if (VhvrComfortPlugin.PointerClickHold.Value > 0)
            {
                _held = true;
                _heldPos = (Vector3)_cursor.GetValue(null, null);   // after the rewind
            }
        }

        // Once a frame: notes where the cursor was when the analog trigger of the pointing hand started to move.
        private static void TrackTrigger(Vector3 cursorNow)
        {
            if (_trackFrame == Time.frameCount)
            {
                return;
            }
            _trackFrame = Time.frameCount;
            float start = VhvrComfortPlugin.PointerTriggerStart.Value;
            _triggerReadable = ReadTrigger(out float value);
            if (!_triggerReadable || start <= 0)
            {
                _pulling = false;
                return;
            }
            if (!_pulling && value >= start)
            {
                _pulling = true;
                _pullStartPos = _histCount > 0 ? _histPos[_histHead] : cursorNow;   // the cursor just before it moved
                _pullStartTime = Time.unscaledTime;
            }
            else if (_pulling && value < start * 0.5f)
            {
                _pulling = false;   // let go (with a little hysteresis, so a trembling finger does not restart it)
            }
        }

        // The analog trigger of the hand holding the laser (the right hand if that cannot be told).
        private static bool ReadTrigger(out float value)
        {
            value = 0f;
            XRNode node = XRNode.RightHand;
            if (_activePointer != null && _leftPointer != null)
            {
                object active = _activePointer.GetValue(null, null);
                if (active != null && ReferenceEquals(active, _leftPointer.GetValue(null, null)))
                {
                    node = XRNode.LeftHand;
                }
            }
            var device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(CommonUsages.trigger, out value);
        }

        // On the press: back to where the cursor was when the trigger started to move.
        private static void Rewind(Vector3 current)
        {
            if (VhvrComfortPlugin.PointerTriggerStart.Value <= 0)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (_triggerReadable)
            {
                if (_pulling && now - _pullStartTime <= MaxPullTime &&
                    (_pullStartPos - current).magnitude <= VhvrComfortPlugin.PointerJumpPixels.Value)
                {
                    _cursor.SetValue(null, _pullStartPos, null);
                    _smoothed = _pullStartPos;
                }
                return;
            }
            // trigger not readable: back a fixed time instead
            if (_histCount == 0)
            {
                return;
            }
            float target = now - FallbackRewind;
            for (int i = 0; i < _histCount; i++)
            {
                int k = (_histHead - i + HistorySize) % HistorySize;
                if (_histTime[k] > target)
                {
                    continue;
                }
                if (now - _histTime[k] > FallbackRewind + 0.1f ||
                    (_histPos[k] - current).magnitude > VhvrComfortPlugin.PointerJumpPixels.Value)
                {
                    return;   // too old (pointer was elsewhere) or a deliberate move: leave it
                }
                _cursor.SetValue(null, _histPos[k], null);
                _smoothed = _histPos[k];
                return;
            }
        }
    }

    // 2. Bow: VHVR aims along the line from the drawing hand to the arrow rest (BowLocalManager.getAimDir), so both
    // hands' shaking moves the shot. While the bow hand's grip alone is held, that direction is smoothed.
    // (Grip + trigger on the bow hand is VHVR's own "aim with the bow hand only": left alone.)
    internal static class BowPatch
    {
        private static PropertyInfo _bowHand;   // VRPlayer.bowHandInputSource
        private static object _grab, _use;
        private static int _steadyFrame = -1;   // the input is read once per frame, getAimDir runs several times
        private static bool _steadyThisFrame;
        private static Vector3 _smoothed;
        private static bool _active;
        private static float _lastTime;

        internal static void Apply(Harmony harmony, ManualLogSource log)
        {
            // looked up once here: a type search over all assemblies every frame froze the game while drawing
            var bow = AccessTools.TypeByName("ValheimVRMod.Scripts.BowLocalManager");
            var player = AccessTools.TypeByName("ValheimVRMod.VRCore.VRPlayer");
            var aim = bow == null ? null : AccessTools.Method(bow, "getAimDir");
            _bowHand = player == null ? null : AccessTools.Property(player, "bowHandInputSource");
            if (aim == null || _bowHand == null)
            {
                log.LogWarning("VHVR bow not found (VHVR changed?): steady bow off");
                return;
            }
            harmony.Patch(aim, postfix: new HarmonyMethod(typeof(BowPatch), nameof(AfterAim)));
        }

        private static bool Steady()
        {
            if (_steadyFrame != Time.frameCount)
            {
                _steadyFrame = Time.frameCount;
                if (_grab == null) { _grab = VrInput.Action("valheim_Grab"); }
                if (_use == null) { _use = VrInput.Action("valheim_Use"); }
                object hand = _bowHand.GetValue(null, null);
                bool grip = VhvrComfortPlugin.BowMode.Value == BowActivation.Always || VrInput.Held(_grab, hand);
                _steadyThisFrame = grip && !VrInput.Held(_use, hand);
            }
            return _steadyThisFrame;
        }

        private static void AfterAim(ref Vector3 __result)
        {
            float tau = VhvrComfortPlugin.BowSmoothingTime.Value;
            float now = Time.unscaledTime;
            bool steady = VhvrComfortPlugin.BowOn.Value && tau > 0 && Steady();
            if (!steady || !_active || now - _lastTime > VhvrComfortPlugin.ResetAfterPause)
            {
                _smoothed = __result;   // not held, just pressed, or a pause: follow the hands at once
            }
            else
            {
                float a = 1f - Mathf.Exp(-(now - _lastTime) / tau);
                _smoothed = Vector3.Slerp(_smoothed, __result, a).normalized;
                __result = _smoothed;
            }
            _active = steady;
            _lastTime = now;
        }
    }

    // 3. Radial quick menus: VHVR builds them at a fixed size (icons 10 cm from the centre) with no setting. The
    // circle (radialMenu, the icons' parent) and the hover highlight are scaled here after each of VHVR's updates.
    // Selection goes by the hand's direction from the centre, so a bigger circle needs no other change.
    internal static class QuickMenuPatch
    {
        private static FieldInfo _radialField, _hoverField;
        private static readonly Dictionary<object, Vector3[]> BaseScales = new Dictionary<object, Vector3[]>();

        internal static void Apply(Harmony harmony, ManualLogSource log)
        {
            var quick = AccessTools.TypeByName("ValheimVRMod.Scripts.QuickAbstract");
            var update = quick == null ? null : AccessTools.Method(quick, "Update");
            _radialField = quick == null ? null : AccessTools.Field(quick, "radialMenu");
            _hoverField = quick == null ? null : AccessTools.Field(quick, "hoveredItem");
            if (update == null || _radialField == null || _hoverField == null)
            {
                log.LogWarning("VHVR quick menu not found (VHVR changed?): bigger radial menus off");
                return;
            }
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(QuickMenuPatch), nameof(AfterUpdate)));
        }

        private static void AfterUpdate(object __instance)
        {
            var radial = _radialField.GetValue(__instance) as GameObject;
            var hover = _hoverField.GetValue(__instance) as GameObject;
            if (radial == null || hover == null)
            {
                return;
            }
            if (!BaseScales.TryGetValue(__instance, out var bases))
            {
                // VHVR's own sizes, taken before the first change
                bases = new[] { radial.transform.localScale, hover.transform.localScale };
                BaseScales[__instance] = bases;
            }
            float scale = VhvrComfortPlugin.MenuOn.Value ? VhvrComfortPlugin.MenuScale.Value : 1f;
            radial.transform.localScale = bases[0] * scale;
            hover.transform.localScale = bases[1] * scale;
        }
    }
}

namespace VhvrComfort
{
    // 4. Right stick: VHVR turns crouch (down) and run (up) on as soon as the stick leaves a 0.25 dead zone towards
    // that quarter (hardcoded in its bindings), so a turn that dips a little crouches. The two actions' state is
    // filtered here, in the input backend's BooleanAction (state and GetState, which every VHVR check reads), so
    // the press and release edges stay consistent everywhere.
    internal static class StickPatch
    {
        private static object _crouch, _run;
        private static int _stickFrame = -1;
        private static Vector2 _stick;
        private static bool _stickValid;

        internal static void Apply(Harmony harmony, ManualLogSource log)
        {
            var postfix = new HarmonyMethod(typeof(StickPatch), nameof(Filter));
            int patched = 0;
            foreach (var name in new[] {
                "ValheimVRMod.VRCore.Backends.OpenXRInputBackend+BooleanAction",
                "ValheimVRMod.VRCore.Backends.SteamVRInputBackend+BooleanAction" })
            {
                var type = AccessTools.TypeByName(name);
                if (type == null)
                {
                    continue;
                }
                var state = AccessTools.PropertyGetter(type, "state");
                var getState = AccessTools.Method(type, "GetState");
                if (state != null) { harmony.Patch(state, postfix: postfix); patched++; }
                if (getState != null) { harmony.Patch(getState, postfix: postfix); patched++; }
            }
            if (patched == 0)
            {
                log.LogWarning("VHVR input backend not found (VHVR changed?): firm right stick off");
            }
        }

        // Runs for every boolean action VHVR reads, many times a frame: returns early unless it is pressed.
        private static void Filter(object __instance, ref bool __result)
        {
            if (!__result || !VhvrComfortPlugin.StickOn.Value)
            {
                return;
            }
            if (_crouch == null) { _crouch = VrInput.Action("valheim_ToggleCrouch"); }
            if (_run == null) { _run = VrInput.Action("valheim_ToggleRun"); }
            bool isCrouch = ReferenceEquals(__instance, _crouch);
            bool isRun = !isCrouch && ReferenceEquals(__instance, _run);
            if ((isCrouch && VhvrComfortPlugin.StickCrouch.Value) || (isRun && VhvrComfortPlugin.StickRun.Value))
            {
                __result = FirmPush(isCrouch ? Vector2.down : Vector2.up);
            }
        }

        private static bool FirmPush(Vector2 direction)
        {
            if (_stickFrame != Time.frameCount)
            {
                _stickFrame = Time.frameCount;
                var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                _stickValid = right.isValid && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out _stick);
            }
            if (!_stickValid)
            {
                return true;   // cannot read the stick: leave VHVR's decision alone
            }
            return _stick.magnitude >= VhvrComfortPlugin.StickThreshold.Value &&
                Vector2.Angle(_stick, direction) <= VhvrComfortPlugin.StickMaxAngle.Value;
        }
    }

    // 5. Map zoom: VHVR binds zoom to grip + right stick up/down, and stick down alone to crouch. It skips the crouch
    // only while a laser pointer scrolls, so zooming the map crouched as well. Runs after VHVR's own patch.
    [HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
    internal static class NoCrouchWhileZoomPatch
    {
        private static object _scrollUp, _scrollDown;

        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter(VhvrComfortPlugin.VrModGuid)]
        private static void Prefix(Player __instance, ref bool crouch)
        {
            if (!crouch || !VhvrComfortPlugin.ZoomFixOn.Value || __instance != Player.m_localPlayer)
            {
                return;
            }
            if (_scrollUp == null) { _scrollUp = VrInput.Action("valheim_ScrollUp"); }
            if (_scrollDown == null) { _scrollDown = VrInput.Action("valheim_ScrollDown"); }
            if (!VrInput.Held(_scrollUp, VrInput.Any) && !VrInput.Held(_scrollDown, VrInput.Any))
            {
                return;
            }
            crouch = false;
            // VHVR expected the toggle to go through; keep its idea of "sneaking by stick" right
            Traverse.CreateWithType("ValheimVRMod.Patches.Player_SetControls_SneakPatch")
                .Field("_isJoystickSneaking")
                .SetValue(Traverse.Create(__instance).Field("m_crouchToggled").GetValue<bool>());
        }
    }
}

namespace VhvrComfort
{
    // 6. Inventory: the window is resized and moved, and its left part (inventory) and right part (crafting,
    // skills, trophies...) are brought closer together. Only the inventory, not the build menu or the HUD.
    [HarmonyPatch(typeof(InventoryGui), "Show")]
    internal static class InventoryPatch
    {
        private static readonly string[] PartNames = { "m_player", "m_container", "m_crafting" };
        private static RectTransform _root;
        private static Vector2 _rootPos;   // the game's own position and scale of the window
        private static Vector3 _rootScale;
        private static List<RectTransform> _parts = new List<RectTransform>();
        // what this mod set last frame: if a part still has it, the game's animator did not write it again
        private static readonly Dictionary<RectTransform, Vector2> LastSet = new Dictionary<RectTransform, Vector2>();

        private static void Postfix(InventoryGui __instance)
        {
            var t = Traverse.Create(__instance);
            var root = t.Field("m_inventoryRoot").GetValue<RectTransform>();
            if (root == null)
            {
                return;
            }
            if (root != _root)
            {
                _root = root;
                _rootPos = root.anchoredPosition;
                _rootScale = root.localScale;
                var parts = PartNames.Select(n => t.Field(n).GetValue<RectTransform>()).Where(r => r != null).ToList();
                // a part inside another part moves with it
                _parts = parts.Where(p => !parts.Any(o => o != p && p.IsChildOf(o))).ToList();
            }
            // the window as a whole is not animated: set once per opening (switched off: the game's own values)
            bool on = VhvrComfortPlugin.InventoryOn.Value;
            root.localScale = on ? _rootScale * VhvrComfortPlugin.InvScale.Value : _rootScale;
            root.anchoredPosition = on
                ? _rootPos + new Vector2(VhvrComfortPlugin.InvShiftX.Value, -VhvrComfortPlugin.InvShiftDown.Value)
                : _rootPos;
        }

        // Called from LateUpdate, i.e. after the inventory's opening animation has placed the parts for this frame
        // (it rewrites their positions every frame, so moving them once in Show() did nothing).
        internal static void AfterAnimation()
        {
            if (!VhvrComfortPlugin.InventoryOn.Value || InventoryGui.instance == null || !InventoryGui.IsVisible() || _root == null)
            {
                LastSet.Clear();
                return;
            }
            float gather = VhvrComfortPlugin.InvGather.Value;
            foreach (var p in _parts)
            {
                if (p == null)
                {
                    continue;
                }
                Vector2 now = p.anchoredPosition;
                if (LastSet.TryGetValue(p, out var mine) && now == mine)
                {
                    continue;   // not rewritten since our move: already in place
                }
                // each part moves towards the middle of the window: anchored left -> right, anchored right -> left
                float dir = p.anchorMin.x < 0.5f ? 1f : -1f;
                var moved = now + new Vector2(dir * gather, 0);
                p.anchoredPosition = moved;
                LastSet[p] = moved;
            }
        }
    }

    // The split-stack dialog: kept inside the screen, amount set with a controller stick.
    internal static class SplitHelper
    {
        private const float DeadZone = 0.6f;
        private const float RepeatDelay = 0.35f;
        private const float RepeatInterval = 0.07f;
        private const float EdgeMargin = 20f;   // UI pixels between the dialog and the screen edge

        private static readonly AccessTools.FieldRef<InventoryGui, SplitDialog> DialogRef =
            AccessTools.FieldRefAccess<InventoryGui, SplitDialog>("m_splitDialog");
        private static readonly AccessTools.FieldRef<SplitDialog, RectTransform> PanelRef =
            AccessTools.FieldRefAccess<SplitDialog, RectTransform>("m_panel");
        private static readonly AccessTools.FieldRef<SplitDialog, Slider> SliderRef =
            AccessTools.FieldRefAccess<SplitDialog, Slider>("m_splitSlider");

        private static readonly XRNode[] Hands = { XRNode.LeftHand, XRNode.RightHand };
        private static readonly Vector3[] Corners = new Vector3[4];

        private static RectTransform _panel;
        private static RectTransform _screen;
        private static int _heldStep;
        private static float _nextRepeat;

        private static RectTransform OpenPanel(out SplitDialog dialog)
        {
            dialog = null;
            var gui = InventoryGui.instance;
            if (!VhvrComfortPlugin.InventoryOn.Value || gui == null || !InventoryGui.IsVisible())
            {
                return null;
            }
            dialog = DialogRef(gui);
            var panel = dialog == null ? null : PanelRef(dialog);
            return panel != null && panel.gameObject.activeInHierarchy ? panel : null;
        }

        // True while the split dialog is open and the stick sets its amount.
        internal static bool StickInUse()
        {
            return VhvrComfortPlugin.SplitStick.Value && OpenPanel(out _) != null;
        }

        internal static void Update()
        {
            var panel = OpenPanel(out var dialog);
            if (panel == null)
            {
                _heldStep = 0;
                return;
            }
            KeepInside(panel);
            if (VhvrComfortPlugin.SplitStick.Value)
            {
                StickControl(SliderRef(dialog));
            }
        }

        private static void KeepInside(RectTransform panel)
        {
            if (panel != _panel)
            {
                _panel = panel;
                var canvas = panel.GetComponentInParent<Canvas>();
                _screen = canvas == null ? null : canvas.rootCanvas.transform as RectTransform;
            }
            if (_screen == null)
            {
                return;
            }
            panel.GetWorldCorners(Corners);
            Vector2 min = _screen.InverseTransformPoint(Corners[0]);
            Vector2 max = _screen.InverseTransformPoint(Corners[2]);
            Rect area = _screen.rect;
            float dx = Push(min.x, max.x, area.xMin + EdgeMargin, area.xMax - EdgeMargin);
            float dy = Push(min.y, max.y, area.yMin + EdgeMargin, area.yMax - EdgeMargin);
            if (dx != 0f || dy != 0f)
            {
                panel.position += _screen.TransformVector(new Vector3(dx, dy, 0f));
            }
        }

        // How far to move [lo, hi] so that it lies inside [min, max] (or starts at min if it is wider).
        private static float Push(float lo, float hi, float min, float max)
        {
            if (lo < min)
            {
                return min - lo;
            }
            if (hi > max)
            {
                return System.Math.Max(max - hi, min - lo);
            }
            return 0f;
        }

        private static void StickControl(Slider slider)
        {
            if (slider == null)
            {
                return;
            }
            Vector2 stick = ReadStick();
            int step = 0;
            if (Mathf.Abs(stick.x) >= DeadZone && Mathf.Abs(stick.x) >= Mathf.Abs(stick.y))
            {
                step = stick.x > 0 ? 1 : -1;
            }
            else if (Mathf.Abs(stick.y) >= DeadZone)
            {
                int big = VhvrComfortPlugin.SplitBigStep.Value;
                step = stick.y > 0 ? big : -big;
            }

            float now = Time.unscaledTime;
            if (step == 0)
            {
                _heldStep = 0;
                return;
            }
            if (step != _heldStep)
            {
                _heldStep = step;
                _nextRepeat = now + RepeatDelay;
            }
            else if (now >= _nextRepeat)
            {
                _nextRepeat = now + RepeatInterval;
            }
            else
            {
                return;
            }
            // setting value fires onValueChanged, which updates the amount shown in the dialog
            slider.value = Mathf.Clamp(slider.value + step, slider.minValue, slider.maxValue);
        }

        // The stick pushed furthest, from either hand.
        private static Vector2 ReadStick()
        {
            Vector2 best = Vector2.zero;
            foreach (var node in Hands)
            {
                var device = InputDevices.GetDeviceAtXRNode(node);
                if (device.isValid && device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v) &&
                    v.sqrMagnitude > best.sqrMagnitude)
                {
                    best = v;
                }
            }
            return best;
        }
    }

    // The game reads walking from the left stick through ZInput.GetJoyLeftStick, and the VR mod adds the
    // controller stick there in its own postfix. Running after it, this one zeroes the result while the
    // stick sets the split amount, so the character stays where it is.
    [HarmonyPatch(typeof(ZInput), nameof(ZInput.GetJoyLeftStick))]
    internal static class SplitStickBlockPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(ref Vector2 __result)
        {
            if (SplitHelper.StickInUse())
            {
                __result = Vector2.zero;
            }
        }
    }
}
