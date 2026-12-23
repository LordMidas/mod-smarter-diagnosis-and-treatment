using System.Collections.Generic;
using GLib;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace ModSmarterDiagnosisAndTreatment
{
    /// <summary>
    /// Repairs saves with an event that never became active. The event scripts set their state at the end of Activate,
    /// so an exception while they create their patients leaves a script without a state: it never completes, its time
    /// runs into negatives, it blocks every new event, and it is saved with the game. Versions up to 1.0.2 of this mod
    /// caused that exception (KeepUndressed, a patient without a medical condition). A saved event script without a
    /// state is never valid, so it is removed and its patients become ordinary ones, as when vanilla ends an event.
    /// </summary>
    [HarmonyPatch(typeof(GlobalScriptManager), nameof(GlobalScriptManager.Load))]
    public static class GlobalScriptManager_Load
    {
        // Always patched, so affected saves are repaired whatever the settings are.
        public static void Postfix(GlobalScriptManager __instance)
        {
            List<GlobalScript> scripts = __instance.m_scriptEntities;
            for (int index = scripts.Count - 1; index >= 0; index--)
            {
                GlobalScript script = scripts[index];
                if (!IsStuckEvent(script))
                    continue;

                scripts.RemoveAt(index);
                ReleasePatients(script);
                Debug.LogWarning("[ModSmarterDiagnosisAndTreatment] Removed an event that never started from the save: " + script.m_stateData.m_scriptName);
            }
        }

        // Only the events: level scripts have states of their own.
        private static bool IsStuckEvent(GlobalScript script)
        {
            return (script is EventScriptCrash || script is EventScriptNaturalDisaster || script is EventScriptPandemic) &&
                string.IsNullOrEmpty(script.m_stateData.m_state);
        }

        private static void ReleasePatients(GlobalScript script)
        {
            foreach (EntityIDPointer<Entity> pointer in script.m_stateData.m_characters)
            {
                Entity entity = pointer.GetEntity();
                BehaviorPatient patient = entity == null ? null : entity.GetComponent<BehaviorPatient>();
                if (patient != null)
                    patient.m_state.m_eventState = PatientEventState.EVENT_FINISHED;
            }
        }
    }
}
