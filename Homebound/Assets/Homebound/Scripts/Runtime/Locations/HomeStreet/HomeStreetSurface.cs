using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 曲面的點陣（車身、車窗艙、輪胎）：rows × cols 個點，row 沿著一個方向（例如車身剖面繞一圈）、col 沿著另一個方向（例如車身的長度）。
    /// 點先全部放好，再整張一起算平滑的法線（<see cref="ComputeNormals"/>），最後用 <see cref="HomeStreetMeshBuilder.AddSurface"/>
    /// 把各區的格子分給不同的材質（車漆、玻璃、燈），分界兩邊的明暗是連續的，不用另外疊一層。
    /// WrapRows／WrapCols：那個方向頭尾相接（例如剖面繞一圈、輪胎繞一圈）。
    /// </summary>
    public sealed class HomeStreetSurface
    {
        public readonly int Rows;
        public readonly int Cols;
        public readonly bool WrapRows;
        public readonly bool WrapCols;
        public readonly Vector3[] Positions;
        public readonly Vector3[] Normals;

        public HomeStreetSurface(int rows, int cols, bool wrapRows, bool wrapCols)
        {
            Rows = rows;
            Cols = cols;
            WrapRows = wrapRows;
            WrapCols = wrapCols;
            Positions = new Vector3[rows * cols];
            Normals = new Vector3[rows * cols];
        }

        public Vector3 this[int row, int col]
        {
            get => Positions[row * Cols + col];
            set => Positions[row * Cols + col] = value;
        }

        public Vector3 Normal(int row, int col) => Normals[row * Cols + col];

        /// <summary>把 include 為 true 的格子（null = 全部）加進 mesh，所有頂點用同一個貼圖座標 uv。</summary>
        public void EmitTo(HomeStreetMeshBuilder mesh, Vector2 uv, System.Func<int, int, bool> include = null)
        {
            mesh.AddSurface(this, uv, include);
        }

        /// <summary>
        /// 算每個點的法線：沿 row 方向和沿 col 方向的切線（用前後兩點的差，邊上用單邊）的外積。
        /// 參數化的方向決定了法線指向哪一邊，所以只要用一個已知朝外的點（reference 的那一格，朝外的方向 outward）決定整張的正負號。
        /// 退化的點（例如收成一條線的末端）沿用同一列旁邊那一點的法線。
        /// </summary>
        public void ComputeNormals(int referenceRow, int referenceCol, Vector3 outward)
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    Normals[r * Cols + c] = RawNormal(r, c);
            Vector3 reference = RawNormal(referenceRow, referenceCol);
            float sign = Vector3.Dot(reference, outward) < 0f ? -1f : 1f;
            for (int i = 0; i < Normals.Length; i++) Normals[i] *= sign;

            // 退化的點：找同一列（row）最近的非退化點
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    if (Normals[r * Cols + c].sqrMagnitude > 0.5f) continue;
                    Vector3 fallback = Vector3.zero;
                    for (int d = 1; d < Cols && fallback == Vector3.zero; d++)
                    {
                        if (c + d < Cols && Normals[r * Cols + c + d].sqrMagnitude > 0.5f) fallback = Normals[r * Cols + c + d];
                        else if (c - d >= 0 && Normals[r * Cols + c - d].sqrMagnitude > 0.5f) fallback = Normals[r * Cols + c - d];
                    }
                    for (int d = 1; d < Rows && fallback == Vector3.zero; d++)
                    {
                        if (r + d < Rows && Normals[(r + d) * Cols + c].sqrMagnitude > 0.5f) fallback = Normals[(r + d) * Cols + c];
                        else if (r - d >= 0 && Normals[(r - d) * Cols + c].sqrMagnitude > 0.5f) fallback = Normals[(r - d) * Cols + c];
                    }
                    Normals[r * Cols + c] = fallback == Vector3.zero ? outward.normalized : fallback;
                }
            }
        }

        Vector3 RawNormal(int r, int c)
        {
            Vector3 alongRows = Neighbor(r + 1, c, true) - Neighbor(r - 1, c, true);
            Vector3 alongCols = Neighbor(r, c + 1, false) - Neighbor(r, c - 1, false);
            Vector3 n = Vector3.Cross(alongRows, alongCols);
            return n.sqrMagnitude < 1e-14f ? Vector3.zero : n.normalized;
        }

        Vector3 Neighbor(int r, int c, bool rowDirection)
        {
            if (rowDirection)
                r = WrapRows ? (r + Rows) % Rows : Mathf.Clamp(r, 0, Rows - 1);
            else
                c = WrapCols ? (c + Cols) % Cols : Mathf.Clamp(c, 0, Cols - 1);
            return Positions[r * Cols + c];
        }

        /// <summary>
        /// 旋轉體（輪胎、輪圈）：frame 的 X 軸是旋轉軸，profile 是剖面上的點（x = 沿軸的位置、y = 半徑），繞一圈 segments 段。
        /// 法線的正負號：剖面上第 referenceRow 點、角度 0 的地方，法線要和 outwardLocal（frame 裡的方向；
        /// 角度 0 的半徑方向是 frame 的 +Y）同一側，例如輪胎的胎面用 +Y、輪圈的正面用 +X。
        /// </summary>
        public static HomeStreetSurface Lathe(Matrix4x4 frame, Vector3 center, Vector2[] profile, int segments, int referenceRow, Vector3 outwardLocal)
        {
            var s = new HomeStreetSurface(profile.Length, segments, false, true);
            for (int i = 0; i < profile.Length; i++)
            {
                for (int k = 0; k < segments; k++)
                {
                    float angle = (float)k / segments * Mathf.PI * 2f;
                    var local = new Vector3(profile[i].x, Mathf.Cos(angle) * profile[i].y, Mathf.Sin(angle) * profile[i].y);
                    s[i, k] = frame.MultiplyPoint3x4(center + local);
                }
            }
            s.ComputeNormals(referenceRow, 0, frame.MultiplyVector(outwardLocal));
            return s;
        }

        /// <summary>
        /// 橢球（後照鏡外殼、天線）：frame 裡的中心和三個方向的半徑。
        /// </summary>
        public static HomeStreetSurface Ellipsoid(Matrix4x4 frame, Vector3 center, Vector3 radii, int longitude, int latitude)
        {
            var s = new HomeStreetSurface(latitude + 1, longitude, false, true);
            for (int j = 0; j <= latitude; j++)
            {
                float phi = Mathf.PI * j / latitude;
                for (int i = 0; i < longitude; i++)
                {
                    float theta = Mathf.PI * 2f * i / longitude;
                    var unit = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    s[j, i] = frame.MultiplyPoint3x4(center + Vector3.Scale(unit, radii));
                }
            }
            // 赤道上的點，法線朝外 = 沿著 frame 的 +X
            s.ComputeNormals(latitude / 2, 0, frame.MultiplyVector(Vector3.right));
            return s;
        }
    }
}
