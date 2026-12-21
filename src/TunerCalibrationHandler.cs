using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BlippoAccess
{
    /// <summary>
    /// Announces tuner calibration slider names, values, and lock status.
    /// Tracks which slider is focused and reads value changes.
    /// </summary>
    public static class TunerCalibrationHandler
    {
        private static GameObject _lastSelectedSlider;
        private static readonly Dictionary<TunerProperty, bool> _previousLockState = new();
        private static bool _wasTuned;

        /// <summary>
        /// Called each frame from Main.OnUpdate to track slider focus changes.
        /// </summary>
        public static void Update()
        {
            if (GameManager.currentSystemScreen != SystemScreen.Type.TUNER_CALIBRATION)
                return;

            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == null || selected == _lastSelectedSlider)
                return;

            _lastSelectedSlider = selected;

            // Find the TunerProperty that owns this slider
            var tunerProp = selected.GetComponentInParent<TunerProperty>();
            if (tunerProp == null) return;

            string name = tunerProp.propertyName != null ? tunerProp.propertyName.text : null;
            string value = tunerProp.valueText != null ? tunerProp.valueText.text : null;

            if (string.IsNullOrEmpty(name)) return;

            string announcement = name;
            if (!string.IsNullOrEmpty(value))
                announcement += $", {value}";
            if (tunerProp.locked)
                announcement += $", {Loc.Get("tuner_locked")}";

            ScreenReader.Say(announcement);
            DebugLogger.Log(LogCategory.Handler, "TunerCalibrationHandler", $"Slider focus: {announcement}");
        }

        /// <summary>
        /// Resets tracking state when entering or leaving the tuner screen.
        /// </summary>
        public static void Reset()
        {
            _lastSelectedSlider = null;
            _previousLockState.Clear();
            _wasTuned = false;
        }

        /// <summary>
        /// Announces the current value and lock status change for a tuner property.
        /// Called from SetBarText patch.
        /// </summary>
        private static void AnnouncePropertyChange(TunerProperty property)
        {
            if (property == null || property.valueText == null) return;

            string value = property.valueText.text;
            if (string.IsNullOrEmpty(value)) return;

            // Check for lock status change
            bool wasLocked = _previousLockState.TryGetValue(property, out bool prev) && prev;
            _previousLockState[property] = property.locked;

            if (property.locked && !wasLocked)
            {
                ScreenReader.Say($"{value}, {Loc.Get("tuner_locked")}");
                DebugLogger.Log(LogCategory.Handler, "TunerCalibrationHandler", $"Locked at {value}");
            }
            else if (!property.locked && wasLocked)
            {
                ScreenReader.Say($"{value}, {Loc.Get("tuner_unlocked")}");
                DebugLogger.Log(LogCategory.Handler, "TunerCalibrationHandler", $"Unlocked at {value}");
            }
            else
            {
                ScreenReader.Say(value);
            }
        }

        [HarmonyPatch(typeof(TunerCalibration), "SetBarText")]
        public static class SetBarTextPatch
        {
            /// <summary>
            /// Announces slider value and lock status after the bar text is updated.
            /// </summary>
            public static void Postfix(TunerProperty __0)
            {
                HookLedger.MarkFired(typeof(SetBarTextPatch));
                AnnouncePropertyChange(__0);
            }
        }

        [HarmonyPatch(typeof(TunerCalibration), "CheckIfTuned")]
        public static class CheckIfTunedPatch
        {
            /// <summary>
            /// Announces when all sliders are correctly tuned.
            /// </summary>
            public static void Postfix(bool __result)
            {
                HookLedger.MarkFired(typeof(CheckIfTunedPatch));
                if (__result && !_wasTuned)
                {
                    _wasTuned = true;

                    // Read the status good text if available
                    var tuner = Object.FindAnyObjectByType<TunerCalibration>();
                    string statusText = tuner?.statusGood?.text;
                    string announcement = !string.IsNullOrEmpty(statusText)
                        ? statusText
                        : Loc.Get("tuner_all_tuned");
                    ScreenReader.SayHigh(announcement);
                    DebugLogger.Log(LogCategory.Handler, "TunerCalibrationHandler", "All tuned!");
                }
                else if (!__result)
                {
                    _wasTuned = false;
                }
            }
        }
    }
}
