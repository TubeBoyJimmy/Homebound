using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Dialogue;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 介面的聲音（M5 第七批）：自己去看現有的公開狀態，不改對話、手機的程式。
    /// <list type="bullet">
    /// <item>對話前進：對話框上的台詞結束（你按了繼續，換下一句或出現選項、對話結束）時響一下（<see cref="DialogueView.IsShowingLine"/>、<see cref="DialogueView.Text"/>）。</item>
    /// <item>選項確認：意圖路由器接受了「選擇」（<see cref="InteractionRouter.IntentHandled"/>；桌面的數字鍵、VR 的扳機都經過它）。</item>
    /// <item>手機收到訊息：手機的訊息清單（<see cref="PhoneLog.Messages"/>）多了一則不是你自己傳的。讀檔時已經有的不算。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class UiAudio : MonoBehaviour
    {
        AudioService _audio;
        DialogueView _view;
        InteractionRouter _router;
        PhoneLog _phone;
        bool _lineShowing;
        string _lineText;
        PhoneMessage _lastMessage;

        public void Init(GameRoot root, AudioService audio)
        {
            _audio = audio;
            Watch(root != null && root.Dialogue != null ? root.Dialogue.View : null, root != null ? root.Router : null,
                root != null && root.State != null ? root.State.Phone : null);
        }

        /// <summary>看哪一個對話框、路由器、手機（GameRoot 開機時設定；測試可以換成自己建的）。</summary>
        public void Watch(DialogueView view, InteractionRouter router, PhoneLog phone)
        {
            if (_router != null) _router.IntentHandled -= OnIntentHandled;
            _view = view;
            _router = router;
            _phone = phone;
            if (_router != null) _router.IntentHandled += OnIntentHandled;
            _lineShowing = _view != null && _view.IsShowingLine;
            _lineText = _view != null ? _view.Text : null;
            _lastMessage = LastMessage();
        }

        void OnIntentHandled(IntentResult result)
        {
            if (result.Accepted && result.Intent.Kind == IntentKind.Choose && _audio != null) _audio.Play(Sounds.UiChoice);
        }

        void Update()
        {
            if (_audio == null) return;
            if (_view != null)
            {
                bool showing = _view.IsShowingLine;
                string text = _view.Text;
                // 這一句結束了：不再顯示台詞，或同一幀就換成下一句
                if (_lineShowing && (!showing || text != _lineText)) _audio.Play(Sounds.UiAdvance);
                _lineShowing = showing;
                _lineText = text;
            }
            PhoneMessage last = LastMessage();
            if (last != null && last != _lastMessage && last.from != CharacterIds.Player) _audio.Play(Sounds.PhoneMessage);
            _lastMessage = last;
        }

        PhoneMessage LastMessage()
        {
            if (_phone == null) return null;
            IReadOnlyList<PhoneMessage> messages = _phone.Messages;
            return messages.Count > 0 ? messages[messages.Count - 1] : null;
        }

        void OnDestroy()
        {
            if (_router != null) _router.IntentHandled -= OnIntentHandled;
        }
    }
}
