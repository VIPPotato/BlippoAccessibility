using HarmonyLib;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces credits section titles when navigating or auto-scrolling through credits.
    /// Provides on-demand reading of the current section's credits via F6.
    /// </summary>
    public static class CreditsHandler
    {
        private static int _lastSection = -1;

        /// <summary>
        /// Called each frame from Main.OnUpdate to detect section changes during auto-scroll.
        /// </summary>
        public static void Update()
        {
            if (!Credits.creditsActive) return;

            var credits = Object.FindAnyObjectByType<Credits>();
            if (credits == null) return;

            int current = GetCurrentSection(credits);
            if (current != _lastSection && current >= 0)
            {
                _lastSection = current;
                AnnounceSection(credits, current);
            }
        }

        /// <summary>
        /// Resets tracking state.
        /// </summary>
        public static void Reset()
        {
            _lastSection = -1;
        }

        /// <summary>
        /// Reads the full contents of the current credits section aloud.
        /// </summary>
        public static void ReadCurrentSection()
        {
            if (!Credits.creditsActive)
            {
                DebugLogger.Log(LogCategory.Handler, "CreditsHandler", "Read requested but credits not active");
                return;
            }

            var credits = Object.FindAnyObjectByType<Credits>();
            if (credits == null) return;

            int current = GetCurrentSection(credits);
            if (current < 0 || current >= credits.sections.Count) return;

            var section = credits.sections[current];

            // Read section title
            var creditsSection = section.GetComponent<CreditsSection>();
            string title = GetSectionTitle(creditsSection);

            // Read all credit items in this section
            var creditItems = section.GetComponentsInChildren<Credit>();
            string fullText = !string.IsNullOrEmpty(title) ? title : Loc.Get("credits_section");

            foreach (var credit in creditItems)
            {
                string role = credit.roleTextField != null ? credit.roleTextField.text : null;
                string person = credit.nameTextField != null ? credit.nameTextField.text : null;

                // Clean up TMP tags
                if (!string.IsNullOrEmpty(person))
                    person = CleanTmpTags(person);

                if (!string.IsNullOrEmpty(role) && !string.IsNullOrEmpty(person))
                    fullText += $". {role}, {person}";
                else if (!string.IsNullOrEmpty(person))
                    fullText += $". {person}";
                else if (!string.IsNullOrEmpty(role))
                    fullText += $". {role}";
            }

            ScreenReader.Say(fullText);
            ScreenReader.SetReadableText(fullText);
            DebugLogger.Log(LogCategory.Handler, "CreditsHandler", $"Read section {current}: {title}");
        }

        private static int GetCurrentSection(Credits credits)
        {
            // Access the private currentSection field via Harmony's AccessTools
            var field = AccessTools.Field(typeof(Credits), "currentSection");
            if (field != null)
                return (int)field.GetValue(credits);
            return -1;
        }

        private static void AnnounceSection(Credits credits, int sectionIndex)
        {
            if (sectionIndex < 0 || sectionIndex >= credits.sections.Count) return;

            var section = credits.sections[sectionIndex];
            var creditsSection = section.GetComponent<CreditsSection>();
            string title = GetSectionTitle(creditsSection);

            if (!string.IsNullOrEmpty(title))
            {
                ScreenReader.Say(title);
                DebugLogger.Log(LogCategory.Handler, "CreditsHandler", $"Section: {title}");
            }
        }

        private static string GetSectionTitle(CreditsSection section)
        {
            if (section == null) return null;

            var titleField = AccessTools.Field(typeof(CreditsSection), "titleText");
            if (titleField == null) return null;

            var titleTmp = titleField.GetValue(section) as TMPro.TMP_Text;
            if (titleTmp == null) return null;

            string text = titleTmp.text;
            return string.IsNullOrEmpty(text) ? null : text.Trim();
        }

        /// <summary>
        /// Removes TMP rich text tags like uppercase/lowercase from credit names.
        /// </summary>
        private static string CleanTmpTags(string text)
        {
            return text
                .Replace("<uppercase>", "")
                .Replace("</uppercase>", "")
                .Replace("<lowercase>", "")
                .Replace("</lowercase>", "");
        }
    }
}
