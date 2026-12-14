using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>Требуемое или навязываемое состояние узла.</summary>
    [Serializable]
    public class ComponentStateSpec
    {
        public string componentId;
        public bool setCondition = true;
        public ComponentCondition condition;
        public bool setInstalled;
        public bool installed = true;
        public bool setOpen;
        public bool isOpen;
        public bool setConnector;
        public string connector;
        public bool connectorConnected = true;
    }

    /// <summary>Типовая неисправность АДМ.</summary>
    [CreateAssetMenu(menuName = "ADM/Fault Definition", fileName = "FLT_")]
    public class FaultDefinition : ScriptableObject
    {
        public string id;
        [Header("Как на реальной машине")]
        public string displayCode;
        public string displayText;

        [Header("Описание")]
        public string title;
        [TextArea] public string cause;
        public List<string> symptoms = new List<string>();

        [Header("Логика")]
        [Tooltip("Что ломается при внедрении неисправности")]
        public List<ComponentStateSpec> effects = new List<ComponentStateSpec>();
        [Tooltip("Состояние, при котором неисправность устранена")]
        public List<ComponentStateSpec> resolvedWhen = new List<ComponentStateSpec>();
        [Tooltip("После ремонта нужен самотест")]
        public bool requiresSelfTest = true;
        public ProcedureDefinition procedure;

        public string sourceRef;
    }
}
