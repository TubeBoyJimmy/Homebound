using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Interactables
{
    /// <summary>固定的抓握點：吊環、扶桿。抓住時變色，放開時恢復。</summary>
    public class GrabHandle : MonoBehaviour, IGrabbable
    {
        static readonly Color HeldColor = new Color(0.35f, 0.75f, 1f);

        Renderer _renderer;
        Color _baseColor;

        public string InteractableName => name;
        public bool IsHeld { get; private set; }

        void Awake()
        {
            _renderer = GetComponent<Renderer>();
            if (_renderer != null) _baseColor = _renderer.material.color;
        }

        public void OnGrabbed(HandSide hand)
        {
            IsHeld = true;
            if (_renderer != null) _renderer.material.color = HeldColor;
        }

        public void OnReleased(HandSide hand)
        {
            IsHeld = false;
            if (_renderer != null) _renderer.material.color = _baseColor;
        }
    }
}
