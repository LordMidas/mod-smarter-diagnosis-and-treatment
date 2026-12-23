using System;
using System.Collections.Generic;
using System.Text;
using GLib;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace ModSmarterDiagnosisAndTreatment
{
    /// <summary>
    /// The mod's ward room types require exam equipment that wards built before installing the mod lack. Such a ward is
    /// invalid (vanilla MISSING_EQUIPMENT): its department stops accepting inpatients, and the ones already in it are
    /// moved, or sent away after half an hour. So a loaded hospital with such wards shows a popup that names them, and
    /// the game stays paused after it is closed, so the player can add the items before any patient leaves.
    /// Stateless: checked on every load until the wards are fixed.
    /// </summary>
    internal static class WardEquipmentWarning
    {
        private const string NotificationId = "MOD_LMSDT_NOTIF_WARD_EQUIPMENT";
        private const int WardIconIndex = 836;
        private const int MaxLines = 6;

        // The equipment tags Database/ModRoomTypes.xml adds to the vanilla ward room types, each with the object whose
        // vanilla name stands for it in the message.
        private static readonly KeyValuePair<string, string>[] AddedEquipment =
        {
            new KeyValuePair<string, string>("ui_cabinets_equipment", "OBJECT_EQUIPMENT_CABINET_TALL"),
            new KeyValuePair<string, string>("ui_crp_scan", "OBJECT_CRP_SCAN"),
            new KeyValuePair<string, string>("ui_clean_hands", "OBJECT_DEZINFECTION")
        };

        public static void ShowIfNeeded()
        {
            HashSet<string> missingTags = new HashSet<string>();
            List<string> wards = new List<string>();
            Dictionary<string, int> wardCounts = new Dictionary<string, int>();

            foreach (Department department in Hospital.Instance.m_departments)
            {
                if (department.IsClosed())
                    continue;

                foreach (EntityIDPointer<Room> pointer in department.m_departmentPersistentData.m_rooms)
                {
                    Room room = pointer.GetEntity();
                    if (room == null || !AddMissingTags(room, missingTags))
                        continue;

                    string ward = StringTable.GetInstance().GetLocalizedText(department.GetDepartmentType()) + ": " +
                        StringTable.GetInstance().GetLocalizedText(room.m_roomPersistentData.m_roomType.Entry);
                    int count;
                    if (!wardCounts.TryGetValue(ward, out count))
                        wards.Add(ward);
                    wardCounts[ward] = count + 1;
                }
            }

            if (wards.Count == 0)
                return;

            NotificationManager manager = NotificationManager.GetInstance();
            int popups = manager.m_popups.Count;
            manager.AddMessage(null, NotificationId, FormatItems(missingTags), FormatWards(wards, wardCounts), string.Empty, WardIconIndex);

            // Closing a popup resumes a game that the popup paused. Here the player has to build first. The player can
            // also set this notification to log only or off in the options; then there is no popup and no pause.
            if (manager.m_popups.Count > popups)
                manager.m_pauseState = NotificationPauseState.GAME_PAUSED;
        }

        /// <summary>Adds the mod's equipment tags the room lacks. False when it is not a ward or lacks none of them.</summary>
        private static bool AddMissingTags(Room room, HashSet<string> missingTags)
        {
            GameDBRoomType roomType = room.m_roomPersistentData.m_roomType.Entry;
            FakeMap<string, int> roomMissingTags = room.m_roomPersistentData.m_missingTags;
            if (roomMissingTags == null || (roomType != ModDb.InpatientWardRoomType && roomType != ModDb.HighPriorityWardRoomType))
                return false;

            bool found = false;
            foreach (KeyValuePair<string, string> equipment in AddedEquipment)
            {
                if (roomMissingTags.ContainsKey(equipment.Key))
                {
                    missingTags.Add(equipment.Key);
                    found = true;
                }
            }

            return found;
        }

        private static string FormatItems(HashSet<string> missingTags)
        {
            List<string> items = new List<string>();
            foreach (KeyValuePair<string, string> equipment in AddedEquipment)
            {
                // Some languages break the object name over two lines for its button.
                if (missingTags.Contains(equipment.Key))
                    items.Add(StringTable.GetInstance().GetLocalizedText(equipment.Value).Replace("-\n", string.Empty).Replace('\n', ' '));
            }

            return string.Join(", ", items.ToArray());
        }

        private static string FormatWards(List<string> wards, Dictionary<string, int> wardCounts)
        {
            StringBuilder builder = new StringBuilder();
            for (int index = 0; index < wards.Count; index++)
            {
                if (index > 0)
                    builder.Append('\n');

                if (index == MaxLines)
                {
                    builder.Append("...");
                    break;
                }

                builder.Append(wards[index]);
                if (wardCounts[wards[index]] > 1)
                    builder.Append(" x").Append(wardCounts[wards[index]]);
            }

            return builder.ToString();
        }
    }

    /// <summary>Checks the wards once a save or scenario is loaded and its rooms are validated.</summary>
    [HarmonyPatch(typeof(InGameMenuController), nameof(InGameMenuController.Load))]
    public static class InGameMenuController_Load
    {
        // Always patched, like the ward room types it warns about.
        public static void Postfix(string loadFileName)
        {
            // Campaign and tutorial levels run their own scripted start. A failed load has already left the hospital.
            if (string.IsNullOrEmpty(loadFileName) || PlayerProfile.Instance.m_currentLevel != null || Database.sm_loadErrors.Count > 0)
                return;

            try
            {
                WardEquipmentWarning.ShowIfNeeded();
            }
            catch (Exception ex)
            {
                Debug.LogError("[ModSmarterDiagnosisAndTreatment] Ward equipment check failed: " + ex);
            }
        }
    }
}
