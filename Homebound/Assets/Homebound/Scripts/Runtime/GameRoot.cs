using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Runtime
{
    /// <summary>
    /// 組合根（DESIGN.md §4.4）：Boot 場景裡唯一的物件，開機時組裝整個遊戲。
    /// M0：灰盒車廂、桌面玩家、角色佔位。M1 接上 VR 玩家，M3 接上 Core 服務。
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        const float EyeHeight = 1.6f;

        /// <summary>女主角的暫定位置：玩家起點前方 2 公尺、偏右。</summary>
        static readonly Vector3 HeroineSpot = new Vector3(0.6f, 0f, 2f);

        /// <summary>目前使用的輸入裝置。</summary>
        public IInteractionDevice Device { get; private set; }

        void Start()
        {
            CreateFillLight();

            var player = new GameObject("Player");
            Camera cam = CreateCamera(player.transform);
            Device = new DesktopInteractionDevice(cam);

            GameObject car = TrainCarBuilder.Build(Vector3.zero);

            var characters = new GameObject("Characters");
            characters.transform.SetParent(car.transform, false);
            var loader = characters.AddComponent<CharacterLoader>();
            loader.parent = characters.transform;
            loader.positions = new[] { HeroineSpot };

            player.AddComponent<FirstPersonController>().Init(cam, Device);
        }

        /// <summary>低強度的方向光補光；車廂的主要照明是 TrainCarBuilder 的天花板燈。</summary>
        static void CreateFillLight()
        {
            var go = new GameObject("Fill Light");
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.3f;
        }

        static Camera CreateCamera(Transform player)
        {
            var go = new GameObject("MainCamera");
            go.tag = "MainCamera";
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            go.AddComponent<AudioListener>();
            return go.AddComponent<Camera>();
        }
    }
}
