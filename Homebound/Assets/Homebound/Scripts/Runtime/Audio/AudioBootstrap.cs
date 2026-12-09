using UnityEngine;
using UnityEngine.SceneManagement;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 標題畫面的聲音：標題場景（<see cref="TitleRoot"/>）沒有 GameRoot，所以由這裡在場景載入時建立一個聲音服務
    /// （背景音樂放「散步」、選單的聲音；<see cref="AudioService.CreateForTitle"/>）。不用改標題的程式。
    /// 遊戲的場景（Boot、Commute、VR）由 GameRoot 自己建立，這裡不管。物件在標題場景裡：換場景時一起刪掉。
    /// </summary>
    public static class AudioBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TitleRoot title = TitleRoot.Current;
            if (title == null || title.gameObject.scene != scene) return;
            if (AudioService.Current != null && AudioService.Current.gameObject.scene == scene) return;
            AudioService audio = AudioService.CreateForTitle(title.Content != null ? title.Content.sounds : null);
            SceneManager.MoveGameObjectToScene(audio.gameObject, scene);
        }
    }
}
