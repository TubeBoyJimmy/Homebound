using UnityEngine;

namespace Homebound.Runtime.Photo
{
    /// <summary>拍照的鏡頭碰到了哪一種限制（畫面上說一句；沒有碰到是 None）。</summary>
    public enum PhotoLimit
    {
        None,
        TooClose,
        TooLow,
        TooHigh,
        PitchUp,
        TooFar,
        Blocked,
        Others,
    }

    /// <summary>
    /// 鏡頭四周的世界（<see cref="PhotoCameraRig"/> 只透過這個介面看世界，所以限制的數學可以在 EditMode 用假的世界測）。
    /// 執行時的版本是 <see cref="PhotoSpace"/>（她的骨頭、物理的碰撞體、背景人物的範圍）。
    /// </summary>
    public interface IPhotoSpace
    {
        /// <summary>她身體的中軸（只看 x、z）：站著是腳底的中心，坐著是髖關節。</summary>
        Vector3 Axis { get; }
        /// <summary>地板的高度（鏡頭的高度從這裡算）。</summary>
        float FloorY { get; }
        /// <summary>檢查有沒有撞到牆的起點（她的胸口）。</summary>
        Vector3 Pivot { get; }
        /// <summary>從 from 到 to（鏡頭的球）有沒有被牆、道具擋住；擋住時 fraction 是擋住的地方在這段路的幾分之幾（0–1）。</summary>
        bool Blocked(Vector3 from, Vector3 to, out float fraction);
        /// <summary>鏡頭在不在別人（背景人物）的身體裡。</summary>
        bool InsideOthers(Vector3 position);
        /// <summary>鏡頭到她身體表面的距離（伸出去的手也算；量不到時回傳很大的數）。</summary>
        float BodySurfaceDistance(Vector3 position);
    }

    /// <summary>一個構圖：鏡頭在她的哪個方向、多遠、多高，瞄準哪裡，視角多大。</summary>
    public struct PhotoFraming
    {
        /// <summary>鏡頭在她的哪個方向（度；0 是她的 +Z 那一邊）：鏡頭的位置 = 中軸 + (sin, 0, cos) × 距離。</summary>
        public float Yaw;
        /// <summary>到她中軸的水平距離（公尺）。</summary>
        public float Distance;
        /// <summary>鏡頭離地的高度（公尺）。</summary>
        public float Height;
        /// <summary>瞄準的點往鏡頭的右邊偏多少（公尺；構圖的左右平移）。</summary>
        public float PanX;
        /// <summary>瞄準的點離地多高（公尺）。</summary>
        public float AimHeight;
        /// <summary>垂直視角（度）。</summary>
        public float Fov;
    }

    /// <summary>
    /// 拍照的軌道鏡頭（第八批 W3-C）：以她為中心繞、拉遠拉近、上下移動、變焦、小幅度地左右平移構圖。
    /// <para>
    /// <b>不能突破的限制</b>（R16、R13；任何輸入組合都一樣，EditMode 用很多組隨機輸入打過）：
    /// 鏡頭離地 <see cref="PhotoSpec.MinCameraHeight"/>–<see cref="PhotoSpec.MaxCameraHeight"/> 公尺；
    /// 往上仰不超過 <see cref="PhotoSpec.MaxPitchUpDegrees"/> 度（量法和 ActivitySpot.Validate 一樣：鏡頭正前方的仰角）；
    /// 到她中軸的水平距離不小於 <see cref="PhotoSpec.MinDistance"/> 公尺。這三條在每一個構圖上都先夾好才算數，
    /// 撞到牆、道具、別人時只會「停住」（退回上一個合格的構圖）或「往前推」（還是要符合這三條）。
    /// </para>
    /// <para>
    /// 牆和道具：從她的胸口往鏡頭的方向用一顆球掃過去（<see cref="IPhotoSpace.Blocked"/>）；擋住了就把鏡頭往她那邊推到擋住的地方前面，
    /// 推了之後太近（小於最短距離）就整個不動。鏡頭也不能進到背景人物的身體、不能離她伸出去的手太近（<see cref="PhotoSpec.BodyClearance"/>）。
    /// </para>
    /// 這個類別不碰 Unity 的物件（只用向量的數學），所以可以在 EditMode 直接測。
    /// </summary>
    public sealed class PhotoCameraRig
    {
        readonly IPhotoSpace _space;
        PhotoFraming _framing;

        public PhotoCameraRig(IPhotoSpace space)
        {
            _space = space;
        }

        /// <summary>現在的構圖（一定合格）。</summary>
        public PhotoFraming Framing => _framing;
        /// <summary>剛開始的構圖（R 重設時回到這裡）。</summary>
        public PhotoFraming Initial { get; private set; }
        /// <summary>最近一次的指令碰到了哪一種限制（畫面上說一句）。</summary>
        public PhotoLimit LastLimit { get; private set; }

        public Vector3 Position => PositionOf(_framing);
        public Quaternion Rotation => RotationOf(_framing);
        public float Fov => _framing.Fov;

        /// <summary>
        /// 從一個想要的鏡頭位置開始（你的眼睛，或活動點建議的拍照位置），瞄準她的胸口。
        /// 那裡不合格（太近、太低、撞到牆）時往四周找一個合格的構圖；都找不到時至少符合三條規則（高度、仰角、距離）。
        /// </summary>
        public void Begin(Vector3 desiredCamera, float aimHeight, float fov)
        {
            Vector3 axis = _space.Axis;
            Vector3 flat = desiredCamera - axis;
            flat.y = 0f;
            var start = new PhotoFraming
            {
                Yaw = flat.sqrMagnitude > 1e-6f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : 0f,
                Distance = flat.magnitude,
                Height = desiredCamera.y - _space.FloorY,
                PanX = 0f,
                AimHeight = aimHeight,
                Fov = fov,
            };
            Clamp(ref start);
            if (!TryPlace(ref start, out _))
            {
                // 往四周找：先試原本的方向換距離，再左右轉著找
                bool found = false;
                float[] distances = { start.Distance, PhotoSpec.DefaultDistance, 1.5f, 2.5f, 1.2f, 3.2f, PhotoSpec.MinDistance + 0.05f };
                for (int step = 0; step <= 24 && !found; step++)
                {
                    float yawOffset = (step % 2 == 1 ? 1 : -1) * ((step + 1) / 2) * 15f;
                    foreach (float d in distances)
                    {
                        PhotoFraming candidate = start;
                        candidate.Yaw = start.Yaw + yawOffset;
                        candidate.Distance = d;
                        Clamp(ref candidate);
                        if (!TryPlace(ref candidate, out _)) continue;
                        start = candidate;
                        found = true;
                        break;
                    }
                }
                // 都不行（例如很擠的地方）：至少三條規則一定符合（Clamp 已經做了）
            }
            _framing = start;
            Initial = start;
            LastLimit = PhotoLimit.None;
        }

        /// <summary>
        /// 套用一幀的指令。整個移動不合格時，試著只做其中一部分（例如繞的時候撞到牆，拉近還是可以）；都不行就停住。
        /// 回傳構圖有沒有改變。
        /// </summary>
        public bool Apply(PhotoCommand command)
        {
            LastLimit = PhotoLimit.None;
            if (command.ResetFraming)
            {
                PhotoFraming reset = Initial;
                Clamp(ref reset);
                if (TryPlace(ref reset, out PhotoLimit why)) _framing = reset;
                else LastLimit = why;
                return true;
            }
            if (!command.MovesCamera) return false;

            PhotoFraming next = _framing;
            next.Yaw += command.Orbit;
            next.Height += command.Rise;
            next.Distance += command.Dolly;
            next.Fov += command.Zoom;
            next.PanX += command.Pan.x;
            next.AimHeight += command.Pan.y;
            PhotoLimit clampLimit = Clamp(ref next);
            if (TryPlace(ref next, out PhotoLimit placeLimit))
            {
                _framing = next;
                LastLimit = clampLimit;
                return true;
            }

            // 整個移動不行：一個一個分開試（只繞、只升降、只遠近…），合格的那幾個照樣動
            LastLimit = placeLimit;
            bool moved = false;
            PhotoFraming part = _framing;
            part.Yaw += command.Orbit;
            moved |= command.Orbit != 0f && TryPart(part);
            part = _framing;
            part.Height += command.Rise;
            moved |= command.Rise != 0f && TryPart(part);
            part = _framing;
            part.Distance += command.Dolly;
            moved |= command.Dolly != 0f && TryPart(part);
            part = _framing;
            part.Fov += command.Zoom;
            moved |= command.Zoom != 0f && TryPart(part);
            part = _framing;
            part.PanX += command.Pan.x;
            part.AimHeight += command.Pan.y;
            moved |= command.Pan != Vector2.zero && TryPart(part);
            return moved;
        }

        /// <summary>只做一部分的移動：夾好、放得下就採用。</summary>
        bool TryPart(PhotoFraming candidate)
        {
            Clamp(ref candidate);
            if (!TryPlace(ref candidate, out _)) return false;
            _framing = candidate;
            return true;
        }

        // ---- 三條規則和構圖的範圍 ----

        /// <summary>
        /// 把構圖夾進範圍：高度、距離、視角、平移，最後照鏡頭的位置調整瞄準的高度，讓仰角不超過上限（也不俯得太低）。
        /// 回傳碰到的第一個限制（給畫面說一句）。
        /// </summary>
        public PhotoLimit Clamp(ref PhotoFraming f)
        {
            PhotoLimit limit = PhotoLimit.None;
            if (f.Height < PhotoSpec.MinCameraHeight) { f.Height = PhotoSpec.MinCameraHeight; limit = PhotoLimit.TooLow; }
            if (f.Height > PhotoSpec.MaxCameraHeight) { f.Height = PhotoSpec.MaxCameraHeight; limit = Pick(limit, PhotoLimit.TooHigh); }
            if (f.Distance < PhotoSpec.MinDistance) { f.Distance = PhotoSpec.MinDistance; limit = Pick(limit, PhotoLimit.TooClose); }
            if (f.Distance > PhotoSpec.MaxDistance) { f.Distance = PhotoSpec.MaxDistance; limit = Pick(limit, PhotoLimit.TooFar); }
            f.Fov = Mathf.Clamp(f.Fov, PhotoSpec.MinFov, PhotoSpec.MaxFov);
            f.PanX = Mathf.Clamp(f.PanX, -PhotoSpec.MaxPan, PhotoSpec.MaxPan);
            f.AimHeight = Mathf.Clamp(f.AimHeight, PhotoSpec.MinAimHeight, PhotoSpec.MaxAimHeight);
            if (float.IsNaN(f.Yaw) || float.IsInfinity(f.Yaw)) f.Yaw = 0f;
            f.Yaw = Mathf.Repeat(f.Yaw + 180f, 360f) - 180f;

            // 仰角：瞄準的點比鏡頭高太多時把瞄準的點降下來（不往上仰超過上限）；太低時升上去
            float run = Mathf.Sqrt(f.Distance * f.Distance + f.PanX * f.PanX);
            float maxRise = run * Mathf.Tan(PhotoSpec.MaxPitchUpDegrees * Mathf.Deg2Rad) - 1e-4f;
            float maxDrop = run * Mathf.Tan(PhotoSpec.MaxPitchDownDegrees * Mathf.Deg2Rad);
            if (f.AimHeight - f.Height > maxRise) { f.AimHeight = f.Height + maxRise; limit = Pick(limit, PhotoLimit.PitchUp); }
            if (f.Height - f.AimHeight > maxDrop) f.AimHeight = f.Height - maxDrop;
            return limit;
        }

        static PhotoLimit Pick(PhotoLimit current, PhotoLimit next) => current == PhotoLimit.None ? next : current;

        /// <summary>
        /// 這個構圖在世界裡合不合格：沒有在別人的身體裡、離她伸出去的手夠遠、從她的胸口到鏡頭沒有被牆或道具擋住。
        /// 擋住時把鏡頭往她那邊推（三條規則照樣要符合）；推不了就不合格。合格時 f 是最後的位置。
        /// </summary>
        public bool TryPlace(ref PhotoFraming f, out PhotoLimit why)
        {
            why = PhotoLimit.None;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector3 position = PositionOf(f);
                if (_space.InsideOthers(position))
                {
                    why = PhotoLimit.Others;
                    return false;
                }
                if (_space.BodySurfaceDistance(position) < PhotoSpec.BodyClearance)
                {
                    // 她伸出去的手（揮手、比 YA）離鏡頭太近：往後退一點再試
                    f.Distance += 0.1f;
                    if (f.Distance > PhotoSpec.MaxDistance)
                    {
                        why = PhotoLimit.TooClose;
                        return false;
                    }
                    Clamp(ref f);
                    continue;
                }
                if (!_space.Blocked(_space.Pivot, position, out float fraction)) return Valid(f, ref why);
                // 往前推：停在擋住的地方前面一點
                float pushed = f.Distance * Mathf.Clamp01(fraction) - PhotoSpec.WallMargin - 0.02f;
                if (pushed < PhotoSpec.MinDistance)
                {
                    why = PhotoLimit.Blocked;
                    return false;
                }
                f.Distance = pushed;
                Clamp(ref f);
            }
            why = PhotoLimit.Blocked;
            return false;
        }

        /// <summary>最後再確認一次三條規則（理論上 Clamp 已經保證；這裡是保險）。</summary>
        bool Valid(PhotoFraming f, ref PhotoLimit why)
        {
            Vector3 position = PositionOf(f);
            float height = position.y - _space.FloorY;
            if (height < PhotoSpec.MinCameraHeight - 1e-3f || height > PhotoSpec.MaxCameraHeight + 1e-3f) { why = PhotoLimit.TooLow; return false; }
            if (HorizontalDistance(position) < PhotoSpec.MinDistance - 1e-3f) { why = PhotoLimit.TooClose; return false; }
            if (PitchUpDegrees(RotationOf(f)) > PhotoSpec.MaxPitchUpDegrees + 1e-2f) { why = PhotoLimit.PitchUp; return false; }
            return true;
        }

        // ---- 構圖 → 鏡頭 ----

        public Vector3 PositionOf(PhotoFraming f)
        {
            Vector3 axis = _space.Axis;
            float yaw = f.Yaw * Mathf.Deg2Rad;
            return new Vector3(axis.x + Mathf.Sin(yaw) * f.Distance, _space.FloorY + f.Height, axis.z + Mathf.Cos(yaw) * f.Distance);
        }

        /// <summary>瞄準的點：她的中軸上、離地 AimHeight，往鏡頭的右邊平移 PanX。</summary>
        public Vector3 AimOf(PhotoFraming f)
        {
            Vector3 axis = _space.Axis;
            float yaw = f.Yaw * Mathf.Deg2Rad;
            var right = new Vector3(-Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            return new Vector3(axis.x, _space.FloorY + f.AimHeight, axis.z) + right * f.PanX;
        }

        /// <summary>鏡頭的方向：看著瞄準的點，仰角再夾一次（保險）。</summary>
        public Quaternion RotationOf(PhotoFraming f)
        {
            Vector3 direction = AimOf(f) - PositionOf(f);
            if (direction.sqrMagnitude < 1e-8f) direction = new Vector3(-Mathf.Sin(f.Yaw * Mathf.Deg2Rad), 0f, -Mathf.Cos(f.Yaw * Mathf.Deg2Rad));
            direction.Normalize();
            float pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            float clamped = Mathf.Clamp(pitch, -PhotoSpec.MaxPitchDownDegrees, PhotoSpec.MaxPitchUpDegrees);
            if (!Mathf.Approximately(pitch, clamped))
            {
                var flat = new Vector3(direction.x, 0f, direction.z);
                if (flat.sqrMagnitude < 1e-8f) flat = Vector3.forward;
                flat.Normalize();
                float r = clamped * Mathf.Deg2Rad;
                direction = flat * Mathf.Cos(r) + Vector3.up * Mathf.Sin(r);
            }
            return Quaternion.LookRotation(direction, Vector3.up);
        }

        /// <summary>鏡頭往上仰幾度（正的往上）：和 ActivitySpot.Validate 同一種量法。</summary>
        public static float PitchUpDegrees(Quaternion rotation)
        {
            Vector3 forward = rotation * Vector3.forward;
            return Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>這個位置到她中軸的水平距離。</summary>
        public float HorizontalDistance(Vector3 position)
        {
            Vector3 axis = _space.Axis;
            return new Vector2(position.x - axis.x, position.z - axis.z).magnitude;
        }

        /// <summary>這個位置離地多高。</summary>
        public float HeightOf(Vector3 position) => position.y - _space.FloorY;
    }
}
