using System.Collections.Generic;
using HarmonyLib;
using TMPro;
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
        private static ReviewSnapshot _review;

        private sealed class ReviewSnapshot
        {
            internal readonly TunerCalibration Screen;
            internal readonly TunerProperty Property;
            internal readonly string Text;

            internal ReviewSnapshot(TunerCalibration screen, TunerProperty property, string text)
            {
                Screen = screen;
                Property = property;
                Text = text;
            }

            internal bool IsCurrent() => _review == this && Screen != null && CurrentTuner() == Screen
                && FocusedProperty(Screen) == Property;
        }

        private static TunerCalibration CurrentTuner()
        {
            if (!Application.isFocused || GameManager.currentSystemScreen != SystemScreen.Type.TUNER_CALIBRATION
                || SignalLoss.up || CreditsHandler.IsActive) return null;
            var bookshelf = Bookshelf.instance;
            if (bookshelf == null || bookshelf.systemScreens == null
                || !bookshelf.systemScreens.TryGetValue(SystemScreen.Type.TUNER_CALIBRATION, out var screen)) return null;
            var tuner = screen as TunerCalibration;
            return tuner != null && tuner.isActiveAndEnabled && tuner.screenEnabled ? tuner : null;
        }

        private static TunerProperty FocusedProperty(TunerCalibration tuner)
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == null || !selected.activeInHierarchy) return null;
            var property = selected.GetComponentInParent<TunerProperty>();
            return property != null && property.isActiveAndEnabled
                && (property == tuner.frequencyMin || property == tuner.frequencyMax
                    || property == tuner.eVRP || property == tuner.eARCP) ? property : null;
        }

        internal static void PrepareReview()
        {
            var tuner = CurrentTuner();
            if (tuner == null) { _review = null; return; }
            var property = FocusedProperty(tuner);
            string status = VisibleText(tuner.statusGood);
            if (status.Length == 0) status = VisibleText(tuner.statusBad);
            string slider = property == null ? null : DescribeProperty(property,
                VisibleText(property.propertyName), VisibleText(property.valueText));
            string text = status.Length == 0 ? slider : string.IsNullOrEmpty(slider) ? status : status + "\n" + slider;
            if (_review == null || _review.Screen != tuner || _review.Property != property || _review.Text != text)
                _review = new ReviewSnapshot(tuner, property, text);
            ScreenReader.UseReadableSnapshot(_review.Text, _review.IsCurrent);
        }

        private static string VisibleText(TMP_Text text) =>
            text != null && text.isActiveAndEnabled ? UiText.Clean(text.text) : string.Empty;

        private static string DescribeValue(TunerProperty property, string value) => TunerGuidance.Describe(
            value, property.correctValue, property.locked,
            Loc.Get("tuner_locked"), Loc.Get("tuner_too_low"), Loc.Get("tuner_too_high"));

        private static string DescribeProperty(TunerProperty property, string name, string value)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!string.IsNullOrEmpty(value)) return name + ", " + DescribeValue(property, value);
            return property.locked ? $"{name}, {Loc.Get("tuner_locked")}" : name;
        }

        /// <summary>
        /// Called each frame from Main.OnUpdate to track slider focus changes.
        /// </summary>
        public static void Update()
        {
            var tuner = CurrentTuner();
            var selected = tuner != null ? EventSystem.current?.currentSelectedGameObject : null;
            if (selected == _lastSelectedSlider) return;
            _lastSelectedSlider = selected;

            // Find the TunerProperty that owns this slider
            var tunerProp = selected == null ? null : FocusedProperty(tuner);
            if (_review != null && _review.Property != tunerProp) _review = null;
            if (tunerProp == null) return;

            // Give direction on focus as well as on value changes, without a trial nudge.
            string announcement = DescribeProperty(tunerProp, VisibleText(tunerProp.propertyName), VisibleText(tunerProp.valueText));
            if (announcement == null) return;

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
            _review = null;
        }

        /// <summary>
        /// Announces the current value and lock status change for a tuner property.
        /// Called from SetBarText patch.
        /// </summary>
        private static void AnnouncePropertyChange(TunerProperty property)
        {
            if (property == null) return;
            string value = VisibleText(property.valueText);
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
                // The value alone is a number with no direction, which leaves only a blind
                // sweep of all 20 positions. TunerGuidance adds "too low" or "too high" so the
                // player can hold one arrow key instead. Not a hint: the game's own station
                // idents state these targets out loud to everyone.
                ScreenReader.Say(DescribeValue(property, value));
            }
        }

        [HarmonyPatch(typeof(TunerCalibration), "SetBarText")]
        public static class SetBarTextPatch
        {
            /// <summary>
            /// Announces slider value and lock status after the bar text is updated.
            /// </summary>
            /// <remarks>
            /// Fire is recorded before the early returns in <see cref="AnnouncePropertyChange"/>,
            /// so a tuner session that hears no direction can distinguish a hook that never ran
            /// from one that ran and found no readable value.
            /// </remarks>
            public static void Postfix(TunerCalibration __instance, TunerProperty __0, bool __3)
            {
                HookLedger.MarkFired(typeof(SetBarTextPatch));
                // SetBarText redraws the paired bar recursively with __force=false.
                // That bar did not move. Setup also redraws sliders before focus.
                if (!__3 || __0 == null || __instance == null || CurrentTuner() != __instance
                    || FocusedProperty(__instance) != __0) return;
                AnnouncePropertyChange(__0);
            }
        }

        [HarmonyPatch(typeof(TunerCalibration), "CheckIfTuned")]
        public static class CheckIfTunedPatch
        {
            /// <summary>
            /// Announces when all sliders are correctly tuned.
            /// </summary>
            public static void Postfix(TunerCalibration __instance, bool __result)
            {
                HookLedger.MarkFired(typeof(CheckIfTunedPatch));
                if (__instance == null || CurrentTuner() != __instance) return;
                if (__result && !_wasTuned)
                {
                    _wasTuned = true;

                    string statusText = VisibleText(__instance.statusGood);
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
