using UnityEngine;
using ChikanTrain.Core;
using ChikanTrain.Desktop;
using ChikanTrain.Train;
using ChikanTrain.Npc;
using ChikanTrain.UI;

namespace ChikanTrain
{
    /// Phase 2 入口：運行時組裝玩家、車廂、NPC、目擊者、session 與 HUD（DESIGN.md Phase 2）。
    /// 場景保持空場景，全部幾何由程式碼生成，便于快速迭代。
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // 燈光佔位（空場景無燈，Phase 3 再作正式照明）
            var light = new GameObject("Directional Light");
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var li = light.AddComponent<Light>();
            li.type = LightType.Directional;
            li.intensity = 1f;

            // 玩家：視點（眼高 1.6m）＋第一人稱控制器
            var player = new GameObject("Player");
            var camGo = new GameObject("MainCamera");
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();

            Devices.Current = new DesktopInteractionDevice(cam);

            var car = TrainCarBuilder.Build(Vector3.zero);

            // Session：滿足度／可疑值／到站循環
            var sessionGo = new GameObject("GameSession");
            var session = sessionGo.AddComponent<GameSession>();
            session.player = player.transform;

            // NPC 反應系統
            var npcPositions = new[]
            {
                new Vector3(-0.85f, 0.9f, -6f),
                new Vector3(0.85f, 0.9f, -2f),
                new Vector3(0.0f, 0.9f, 3f),
            };
            for (int i = 0; i < npcPositions.Length; i++)
            {
                var npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                npc.name = $"Npc{i}";
                npc.transform.SetParent(car.transform, false);
                npc.transform.localPosition = npcPositions[i];
                npc.AddComponent<NpcController>();
            }

            // 目擊者：車長巡視
            var witness = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            witness.name = "Conductor";
            witness.transform.SetParent(car.transform, false);
            witness.transform.localPosition = new Vector3(0.5f, 0.9f, -8f);
            witness.GetComponent<Renderer>().material.color = new Color(0.4f, 0.3f, 0.2f);
            session.witness = witness.AddComponent<WitnessPatrol>();

            var controller = player.AddComponent<FirstPersonController>();
            controller.Init(cam, Devices.Current);

            // HUD
            var hudGo = new GameObject("Hud");
            hudGo.AddComponent<Hud>();
        }
    }

    /// 桌面第一人稱控制器：讀抽象層，不讀裝置（DESIGN.md §2.1）。
    public class FirstPersonController : MonoBehaviour
    {
        const float WalkSpeed = 1.6f;

        Camera _cam;
        IInteractionDevice _device;

        public void Init(Camera cam, IInteractionDevice device)
        {
            _cam = cam;
            _device = device;
        }

        void Update()
        {
            // 注視
            Vector2 look = _device.LookDelta;
            transform.Rotate(0f, look.x, 0f);
            _cam.transform.Rotate(-look.y, 0f, 0f);

            // 移動（相對注視 yaw）
            Vector2 move = _device.MoveAxis;
            Vector3 dir = transform.right * move.x + transform.forward * move.y;
            Vector3 pos = transform.position + dir * (WalkSpeed * Time.deltaTime);

            // 限制在車廂內（真實尺度，DESIGN.md §2.4）
            pos.x = Mathf.Clamp(pos.x, -0.9f, 0.9f);
            pos.z = Mathf.Clamp(pos.z, -9.5f, 9.5f);
            pos.y = 0f;
            transform.position = pos;
        }
    }
}