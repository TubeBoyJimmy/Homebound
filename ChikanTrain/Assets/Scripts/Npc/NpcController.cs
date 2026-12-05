using UnityEngine;
using ChikanTrain.Core;

namespace ChikanTrain.Npc
{
    public enum NpcState { Idle, Reacted, Confronted, Cooldown }

    /// Phase 2 NPC 反應系統（DESIGN.md §3.3）：
    /// Idle →（被觸碰）Reacted 臉紅 → Confronted 回頭對視（需移開視線）→ Cooldown → Idle。
    public class NpcController : MonoBehaviour
    {
        public NpcState State { get; private set; } = NpcState.Idle;

        const float ReactTime = 2f;
        const float ConfrontTime = 4f;
        const float CooldownTime = 5f;
        const float GazeAwayNeeded = 2f;
        const float GazeDotThreshold = 0.9f; // 注視判定：約 25 度內

        Renderer _rend;
        Material _mat;
        Color _baseColor;
        float _stateTimer;
        float _gazeAwayTimer;

        void Awake()
        {
            // VRM 模型的 Renderer 在子物件；膠囊佔位則在根節點
            _rend = GetComponentInChildren<Renderer>();
            _mat = _rend.material;
            _baseColor = _mat.color;
        }

        public void OnTouched()
        {
            if (State != NpcState.Idle) return;
            State = NpcState.Reacted;
            _stateTimer = ReactTime;
            GameSession.Instance?.AddSatisfaction(5f);
            Debug.Log($"[Npc] {name}：被觸碰 → Reacted，滿足度 +5。");
        }

        void Update()
        {
            switch (State)
            {
                case NpcState.Reacted:
                    _mat.color = Color.Lerp(_mat.color, new Color(1f, 0.6f, 0.7f), 2f * Time.deltaTime);
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        State = NpcState.Confronted;
                        _stateTimer = ConfrontTime;
                        _gazeAwayTimer = 0f;
                        TurnToPlayer();
                        Debug.Log($"[Npc] {name}：回頭了（Confronted）。移開視線 {GazeAwayNeeded}s 可化解。");
                    }
                    break;

                case NpcState.Confronted:
                    if (IsPlayerLooking())
                    {
                        _gazeAwayTimer = 0f;
                        GameSession.Instance?.AddSuspicion(8f * Time.deltaTime);
                    }
                    else
                    {
                        _gazeAwayTimer += Time.deltaTime;
                        if (_gazeAwayTimer >= GazeAwayNeeded) { ToCooldown(); break; }
                    }
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f) ToCooldown();
                    break;

                case NpcState.Cooldown:
                    _mat.color = Color.Lerp(_mat.color, _baseColor, 2f * Time.deltaTime);
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f) State = NpcState.Idle;
                    break;
            }
        }

        void TurnToPlayer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 dir = cam.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir);
        }

        bool IsPlayerLooking()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 to = transform.position + Vector3.up * 0.5f - cam.transform.position;
            if (to.sqrMagnitude < 0.0001f) return false;
            return Vector3.Dot(cam.transform.forward.normalized, to.normalized) > GazeDotThreshold;
        }

        void ToCooldown()
        {
            State = NpcState.Cooldown;
            _stateTimer = CooldownTime;
            Debug.Log($"[Npc] {name}：進入 Cooldown。");
        }
    }
}