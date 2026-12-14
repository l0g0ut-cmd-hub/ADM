using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    [Serializable]
    public class ProcedureStep
    {
        public ActionType action;
        public string componentId;
        [TextArea] public string instruction;
        public string tool;
        [Tooltip("Шаг можно пропустить без штрафа")]
        public bool optional;
    }

    /// <summary>Эталонный порядок действий (ремонт, ТО, инкассация).</summary>
    [CreateAssetMenu(menuName = "ADM/Procedure Definition", fileName = "PRC_")]
    public class ProcedureDefinition : ScriptableObject
    {
        public string id;
        public string title;
        [TextArea] public string summary;
        [Tooltip("Если включено, шаги нужно выполнять строго по порядку")]
        public bool strictOrder = true;
        public List<ProcedureStep> steps = new List<ProcedureStep>();
        public string sourceRef;
    }
}
