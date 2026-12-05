using System;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Interactables
{
    /// <summary>
    /// 可以按的按鈕。按下時閃一下黃色，並記錄按了幾次。
    /// 變色用 MaterialPropertyBlock，不複製材質。
    /// </summary>
    public class PressButton : MonoBehaviour, IPressable
    {
        const float FlashSeconds = 0.3f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] string displayName = "按鈕";

        Renderer _renderer;
        MaterialPropertyBlock _block;
        float _flash;

        public string InteractableName => displayName;
        public int PressCount { get; private set; }
        public event Action Pressed;

        public void SetDisplayName(string value)
        {
            displayName = value;
        }

        void Awake()
        {
            _renderer = GetComponent<Renderer>();
        }

        public void OnPressed()
        {
            PressCount++;
            _flash = FlashSeconds;
            if (_renderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                _renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, Color.yellow);
                _renderer.SetPropertyBlock(_block);
            }
            Pressed?.Invoke();
        }

        void Update()
        {
            if (_flash <= 0f) return;
            _flash -= Time.deltaTime;
            if (_flash <= 0f && _renderer != null) _renderer.SetPropertyBlock(null);
        }
    }
}
