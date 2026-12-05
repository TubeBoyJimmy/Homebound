using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Interactables
{
    /// <summary>
    /// 固定的抓握點：吊環、扶桿。抓住時變色，放開時恢復。
    /// 變色用 MaterialPropertyBlock，不複製材質：車廂有上百個吊環，全部共用同一個材質。
    /// </summary>
    public class GrabHandle : MonoBehaviour, IGrabbable
    {
        static readonly Color HeldColor = new Color(0.35f, 0.75f, 1f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Renderer _renderer;
        MaterialPropertyBlock _block;

        public string InteractableName => name;
        public bool IsHeld { get; private set; }

        void Awake()
        {
            _renderer = GetComponent<Renderer>();
        }

        public void OnGrabbed(HandSide hand)
        {
            IsHeld = true;
            if (_renderer == null) return;
            _block ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, HeldColor);
            _renderer.SetPropertyBlock(_block);
        }

        public void OnReleased(HandSide hand)
        {
            IsHeld = false;
            if (_renderer != null) _renderer.SetPropertyBlock(null);
        }
    }
}
