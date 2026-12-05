using System;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Interactables
{
    /// <summary>可以按的按鈕。按下時閃一下黃色，並記錄按了幾次。</summary>
    public class PressButton : MonoBehaviour, IPressable
    {
        const float FlashSeconds = 0.3f;

        [SerializeField] string displayName = "按鈕";

        Renderer _renderer;
        Color _baseColor;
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
            if (_renderer != null) _baseColor = _renderer.material.color;
        }

        public void OnPressed()
        {
            PressCount++;
            _flash = FlashSeconds;
            if (_renderer != null) _renderer.material.color = Color.yellow;
            Pressed?.Invoke();
        }

        void Update()
        {
            if (_flash <= 0f) return;
            _flash -= Time.deltaTime;
            if (_flash <= 0f && _renderer != null) _renderer.material.color = _baseColor;
        }
    }
}
