using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台電扶梯的動畫：踏板沿著 <see cref="EscalatorPath"/> 以固定速度前進（踏面永遠水平），走到盡頭就繞回起點；
    /// 扶手帶捲動貼圖，和踏板同方向、同速度。
    /// <para>
    /// 繞回去的地方藏在乘降板底下：一圈的長度剛好是「踏板數 × 節距」，走過上端梳齒板的踏板關掉 renderer，
    /// 繞回起點時（s = 0）整階還在下端的乘降板底下，之後才從梳齒板底下出來。下行反過來。
    /// </para>
    /// <para>
    /// 每幀只移動既有的踏板物件、改扶手材質的貼圖位移：不重建網格、不配置記憶體。
    /// 扶手材質是這台電扶梯自己的一份（不是快取裡共用的那份），和網格一起由同一個物件上的 <see cref="PlatformOwnedAssets"/> 在地點刪掉時釋放。
    /// </para>
    /// 只是背景：玩家不能搭（樓梯井整個不在可走範圍裡），沒有碰撞體。
    /// </summary>
    public sealed class StationEscalator : MonoBehaviour
    {
        /// <summary>運轉方向：上行時踏板往 s 增加的方向（往上）走，下行相反。</summary>
        public enum Travel
        {
            Up = 1,
            Down = -1,
        }

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [SerializeField] Travel direction = Travel.Up;
        [SerializeField] float speed = StationPlatformSpec.EscalatorSpeed;

        EscalatorPath _path;
        Transform[] _steps = new Transform[0];
        Renderer[] _renderers;
        bool[] _shown;
        float _x;
        float _pitch;
        float _loop;
        float _hideFrom;
        float _phase;
        double _travelled;
        Material _handrail;
        float _handrailPeriod = 1f;
        float _handrailOffset;

        public Travel Direction
        {
            get => direction;
            set => direction = value;
        }

        /// <summary>沿路線的速度（公尺／秒）。</summary>
        public float Speed
        {
            get => speed;
            set => speed = Mathf.Max(0f, value);
        }

        public EscalatorPath Path => _path;
        public int StepCount => _steps.Length;
        /// <summary>相鄰兩階沿路線的距離。</summary>
        public float Pitch => _pitch;
        /// <summary>繞一圈的長度（= 踏板數 × 節距）。</summary>
        public float LoopLength => _loop;
        /// <summary>s 從這裡開始（過了上端梳齒板）踏板就藏起來，到繞回 0 為止。</summary>
        public float HiddenFrom => _hideFrom;
        /// <summary>開始到現在沿路線走了多遠（上行為正、下行為負；不繞回，測試和量測用）。</summary>
        public double Travelled => _travelled;
        /// <summary>扶手帶貼圖目前的位移（0–1，一格 = <see cref="HandrailPeriod"/> 公尺）。</summary>
        public float HandrailOffset => _handrailOffset;
        /// <summary>扶手帶貼圖沿帶子方向一格幾公尺。扶手帶網格的 u 是沿帶子的距離（公尺），從下端往上端增加。</summary>
        public float HandrailPeriod => _handrailPeriod;
        public Material HandrailMaterial => _handrail;

        public Transform Step(int i) => _steps[i];

        /// <summary>第 i 階前緣目前在路線上的 s（0 到 <see cref="LoopLength"/>）。</summary>
        public float StepDistance(int i) => Mathf.Repeat(_phase + i * _pitch, _loop);

        /// <summary>第 i 階現在看不看得到（在藏起來的那一段時是 false）。</summary>
        public bool IsStepShown(int i) => StepDistance(i) < _hideFrom;

        /// <summary>
        /// 設定路線和零件，並把踏板擺到起始位置。steps 的本地座標由這個元件決定（x 固定為 x，y、z 沿路線）；
        /// renderers 和 steps 一一對應（可以是 null：只測位置時）；handrail 是要捲動的扶手材質（可以是 null）。
        /// </summary>
        public void Configure(EscalatorPath path, float x, float pitch, float hideFrom, Transform[] steps, Renderer[] renderers, Material handrail, float handrailPeriod)
        {
            _path = path;
            _x = x;
            _pitch = pitch;
            _steps = steps ?? new Transform[0];
            _renderers = renderers != null && renderers.Length == _steps.Length ? renderers : null;
            _shown = new bool[_steps.Length];
            _loop = _steps.Length * pitch;
            _hideFrom = Mathf.Min(hideFrom, _loop);
            _handrail = handrail;
            _handrailPeriod = Mathf.Max(1e-3f, handrailPeriod);
            _phase = 0f;
            _travelled = 0d;
            _handrailOffset = 0f;
            for (int i = 0; i < _steps.Length; i++)
            {
                _shown[i] = true;
                if (_renderers != null) _renderers[i].enabled = true;
            }
            Apply();
        }

        /// <summary>
        /// 前進 seconds 秒（Update 每幀用 Time.deltaTime 呼叫；測試可以直接呼叫）。
        /// 扶手：材質的 UV = 網格 UV × 縮放 + 位移，所以位移減少時花紋往 u 增加的方向（往上）走；上行時位移每秒減少 速度 ÷ 一格長度。
        /// </summary>
        public void Advance(float seconds)
        {
            if (_loop <= 0f) return;
            float distance = (int)direction * speed * seconds;
            _travelled += distance;
            _phase = Mathf.Repeat(_phase + distance, _loop);
            _handrailOffset = Mathf.Repeat(_handrailOffset - distance / _handrailPeriod, 1f);
            Apply();
        }

        void Apply()
        {
            for (int i = 0; i < _steps.Length; i++)
            {
                float s = Mathf.Repeat(_phase + i * _pitch, _loop);
                Vector3 p = _path.PositionAt(s);
                p.x = _x;
                _steps[i].localPosition = p;
                bool show = s < _hideFrom;
                if (_renderers != null && _shown[i] != show)
                {
                    _shown[i] = show;
                    _renderers[i].enabled = show;
                }
            }
            if (_handrail != null) _handrail.SetTextureOffset(BaseMapId, new Vector2(_handrailOffset, 0f));
        }

        void Update()
        {
            Advance(Time.deltaTime);
        }
    }
}
