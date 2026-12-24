using UnityEngine;

namespace Adm
{
    /// <summary>Детали крепления видны, только пока узел стоит на своём месте: снятый пьедестал лежит без винтов, пазы пустые.</summary>
    public class HideWhenMoved : MonoBehaviour
    {
        public Transform target;
        Vector3 _home; bool _shown = true; Renderer[] _r;

        void Start() { if (target == null) target = transform.parent; _home = target.localPosition; _r = GetComponentsInChildren<Renderer>(true); }

        void LateUpdate()
        {
            bool on = (target.localPosition - _home).sqrMagnitude < 4e-6f;
            if (on == _shown) return;
            _shown = on; foreach (var r in _r) if (r != null) r.enabled = on;
        }
    }
}
