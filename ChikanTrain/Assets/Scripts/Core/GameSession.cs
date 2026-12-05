using System;
using UnityEngine;
using ChikanTrain.Npc;
using ChikanTrain.Train;

namespace ChikanTrain.Core
{
    /// 階段狀態與主循環（DESIGN.md §3.3）：滿足度、可疑值、到站循環。
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance;

        public Transform player;
        public WitnessPatrol witness;

        public float satisfaction;
        public float suspicion;
        public int stationIndex = 1;
        public float stationDuration = 60f;
        public float stationTimer;

        public event Action OnStationArrived;

        float _handActiveTimer;
        bool _handActive;

        void Awake() { Instance = this; }
        void Start() { stationTimer = stationDuration; }

        public void AddSatisfaction(float v) { satisfaction = Mathf.Clamp(satisfaction + v, 0f, 100f); }

        public void AddSuspicion(float v)
        {
            suspicion = Mathf.Clamp(suspicion + v, 0f, 100f);
            if (suspicion >= 100f) OnCaught();
        }

        void OnCaught()
        {
            Debug.Log($"[Session] 第{stationIndex}站：被抓住了！滿足度 -10、可疑值重置。");
            AddSatisfaction(-10f);
            suspicion = 20f;
        }

        public void MarkHandActive() { _handActiveTimer = 1.5f; }

        void Update()
        {
            // Trigger 互動：右手射線 raycast
            var device = Devices.Current;
            if (device != null && device.GetTriggerPressed(Hand.Right))
            {
                MarkHandActive();
                Ray ray = device.GetHandRay(Hand.Right);
                if (Physics.Raycast(ray, out var hit, 3f))
                {
                    var npc = hit.collider.GetComponent<NpcController>();
                    if (npc != null) npc.OnTouched();
                }
            }
            _handActiveTimer -= Time.deltaTime;
            _handActive = _handActiveTimer > 0f;

            // 目擊者監視：手在動＋被注視 → 可疑值上升
            if (_handActive && witness != null && player != null && witness.IsWatching(player.position))
            {
                AddSuspicion(6f * Time.deltaTime);
            }

            // 到站循環
            stationTimer -= Time.deltaTime;
            if (stationTimer <= 0f)
            {
                stationTimer = stationDuration;
                stationIndex++;
                OnStationArrived?.Invoke();
            }
        }
    }
}