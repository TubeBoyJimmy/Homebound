using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 車廂裡停站時，門外的月台佈景（M5）：車門打開時從車內往外看，看得到月台，而不是一片黑或還在跑的窗外街景。
    /// 照月台這個地點（<see cref="StationPlatformSpec"/>）的尺寸做一段簡化的島式月台：月台面和邊緣的白線、黃色警示磚、
    /// 兩排柱子和雨棚（底下一排排發光的燈具）、對面的軌道、圍牆和只有顏色的燈箱（沒有任何文字）。
    /// 一個網格、一個 Renderer（調色盤材質 <see cref="TrainExteriorMaterials"/>；月台面加一點發光，看起來被雨棚的燈照著，不用即時燈）。
    /// 由 <see cref="CarDoors"/> 控制：到站時從前方滑進來停好，開車時跟著窗外的街景往後退走，看不到了就收起來。
    /// 車廂座標：月台在 <see cref="TrainExteriorSpec.PlatformSide"/> 那一側，月台面比車內地板低 5 公分，邊緣離車體 7.5 公分。
    /// </summary>
    public sealed class StationSetPiece : MonoBehaviour
    {
        public TrainExteriorMaterials Materials { get; private set; }
        public int TriangleCount { get; private set; }
        public int Side { get; private set; }

        /// <summary>沿車長方向的位置（車廂座標的 z；0 = 停好的位置）。</summary>
        public float Offset
        {
            get => transform.localPosition.z;
            set => transform.localPosition = new Vector3(0f, 0f, value);
        }

        /// <summary>畫不畫出來。</summary>
        public bool Shown
        {
            get => gameObject.activeSelf;
            set
            {
                if (gameObject.activeSelf != value) gameObject.SetActive(value);
            }
        }

        /// <summary>在車廂底下建好（一開始收著）。材質、貼圖、網格由車廂負責刪（TrainCarLocation 記下建車廂時產生的東西）。</summary>
        public static StationSetPiece Build(Transform carRoot, int side)
        {
            var go = new GameObject("StationSetPiece");
            go.transform.SetParent(carRoot, false);
            var piece = go.AddComponent<StationSetPiece>();
            piece.Side = side >= 0 ? 1 : -1;
            piece.Materials = TrainExteriorMaterials.Create("StationSetPiece");
            var m = new TrainMesh();
            BuildGeometry(m, piece.Side);
            piece.TriangleCount = m.TriangleCount;
            go.AddComponent<MeshFilter>().sharedMesh = m.ToMesh("StationSetPiece");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = piece.Materials.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            go.SetActive(false);
            return piece;
        }

        static Vector2 U(TrainSwatch swatch) => TrainExteriorMaterials.Uv(swatch);

        /// <summary>
        /// 月台座標換成車廂座標：月台座標的 x 是月台的 +X 側（列車停的那一側）到 -X 側，y 是月台面以上的高度。
        /// 車廂停在 +X 那條軌道上：月台中心線在車廂座標的 side × 6.55，靠車這一邊的月台邊緣在 side × 1.55。
        /// </summary>
        static float Cx(int side, float platformX) => side * (S.TrackCenterX - platformX);
        static float Cy(float platformY) => platformY - TrainExteriorSpec.FloorYOnPlatform;

        static void BuildGeometry(TrainMesh m, int side)
        {
            float half = TrainExteriorSpec.SetPieceHalfLength;
            float z0 = -half, z1 = half;
            float top = Cy(0f);
            float edge = S.PlatformHalfWidth;

            // 月台面：邊緣的壓頂石和白線、警示磚，兩邊對稱（月台座標的 x 由 +5 到 -5）
            (float a, float b, TrainSwatch swatch)[] strips =
            {
                (edge, edge - S.WhiteLineFromEdge, TrainSwatch.PlatformCoping),
                (edge - S.WhiteLineFromEdge, edge - S.WhiteLineFromEdge - S.WhiteLineWidth, TrainSwatch.PlatformWhiteLine),
                (edge - S.WhiteLineFromEdge - S.WhiteLineWidth, edge - 0.30f, TrainSwatch.PlatformCoping),
                (edge - 0.30f, edge - S.TactileFromEdge, TrainSwatch.PlatformFloor),
                (edge - S.TactileFromEdge, edge - S.TactileFromEdge - S.TactileWidth, TrainSwatch.PlatformTactile),
            };
            foreach ((float a, float b, TrainSwatch swatch) in strips)
            {
                m.RectY(top, Cx(side, a), Cx(side, b), z0, z1, 1, U(swatch));
                m.RectY(top, Cx(side, -a), Cx(side, -b), z0, z1, 1, U(swatch));
            }
            float inner = edge - S.TactileFromEdge - S.TactileWidth;
            m.RectY(top, Cx(side, inner), Cx(side, -inner), z0, z1, 1, U(TrainSwatch.PlatformFloor));

            // 月台的邊緣：混凝土版的側面、版底下往內縮的退避空間（兩邊）
            foreach (int e in new[] { 1, -1 })
            {
                float x = Cx(side, e * edge);
                float back = Cx(side, e * (edge - S.UnderEdgeRecess));
                int facing = e > 0 ? -side : side;
                m.RectX(x, Cy(-S.EdgeSlabThickness), top, z0, z1, facing, U(TrainSwatch.PlatformEdgeFace));
                m.RectY(Cy(-S.EdgeSlabThickness), x, back, z0, z1, -1, U(TrainSwatch.PlatformUnder));
                m.RectX(back, Cy(S.FormationY), Cy(-S.EdgeSlabThickness), z0, z1, facing, U(TrainSwatch.PlatformUnder));
            }
            // 兩端的斷面（滑進來、退走時看得到）
            foreach (float z in new[] { z0, z1 })
                m.RectZ(z, Cx(side, edge), Cx(side, -edge), Cy(S.FormationY), top, z > 0f ? 1 : -1, U(TrainSwatch.PlatformEdgeFace));

            // 雨棚：兩排柱子、每 8 公尺一組橫樑，屋面底下三排燈具，靠車這一側的封簷板
            float beamBottom = Cy(S.BeamBottomY);
            float beamTop = Cy(S.BeamBottomY + S.BeamDepth);
            float canopyEdge = S.CanopyHalfWidth;
            for (float z = -half + 6f; z <= half - 1f; z += S.FramePitch)
            {
                foreach (int e in new[] { 1, -1 })
                {
                    float cx = Cx(side, e * S.ColumnX);
                    float h = S.ColumnSize / 2f;
                    m.Box(new Vector3(cx - h, top, z - h), new Vector3(cx + h, beamBottom, z + h), U(TrainSwatch.CanopySteel), TrainMesh.Faces.Sides);
                }
                float bx0 = Mathf.Min(Cx(side, canopyEdge), Cx(side, -canopyEdge));
                float bx1 = Mathf.Max(Cx(side, canopyEdge), Cx(side, -canopyEdge));
                m.Box(new Vector3(bx0, beamBottom, z - 0.12f), new Vector3(bx1, beamTop, z + 0.12f), U(TrainSwatch.CanopySteel),
                    TrainMesh.Faces.NegY | TrainMesh.Faces.PosZ | TrainMesh.Faces.NegZ);
            }
            m.RectY(Cy(S.DeckUnderY), Cx(side, canopyEdge), Cx(side, -canopyEdge), z0, z1, -1, U(TrainSwatch.CanopyUnderside));
            m.RectX(Cx(side, canopyEdge), Cy(S.FasciaBottomY), Cy(S.FasciaTopY), z0, z1, -side, U(TrainSwatch.CanopySteel));
            m.RectY(Cy(S.FasciaBottomY), Cx(side, canopyEdge), Cx(side, canopyEdge - 0.08f), z0, z1, -1, U(TrainSwatch.CanopySteel));
            // 燈具吊在橫樑下面一點（從車內往上看得到一整排亮的燈）
            float lampY = Cy(S.BeamBottomY - 0.06f);
            foreach (float px in new[] { S.FixtureLineX, 0f, -S.FixtureLineX })
            {
                float lx = Cx(side, px);
                for (float z = -half + 0.8f; z <= half - 0.8f; z += S.FixturePitch)
                    m.RectY(lampY, lx - 0.07f, lx + 0.07f, z - S.FixtureLength / 2f, z + S.FixtureLength / 2f, -1, U(TrainSwatch.CanopyLight));
            }

            // 月台中間背對背的長椅（兩處）
            foreach (float z in new[] { -22f, 10f })
            {
                foreach (int facing in new[] { 1, -1 })
                {
                    float back = facing * S.FurnitureBackX;
                    float seatBack = facing * (S.FurnitureBackX + S.BackrestThickness);
                    float front = facing * S.BenchFrontX;
                    float length = S.SeatsPerBench * S.SeatPitch;
                    BoxBetween(m, Cx(side, seatBack), Cx(side, front), Cy(S.SeatSurfaceHeight - 0.05f), Cy(S.SeatSurfaceHeight), z - length / 2f, z + length / 2f, TrainSwatch.BenchSeat);
                    BoxBetween(m, Cx(side, back), Cx(side, seatBack), Cy(S.SeatSurfaceHeight), Cy(S.BackrestTop), z - length / 2f, z + length / 2f, TrainSwatch.BenchSeat);
                    BoxBetween(m, Cx(side, back), Cx(side, front - facing * 0.08f), top, Cy(S.SeatSurfaceHeight - 0.05f), z - length / 2f + 0.1f, z + length / 2f - 0.1f, TrainSwatch.BenchFrame);
                }
            }

            // 對面軌道的兩條鋼軌（地面用窗外街景本來就有的暗色地面：它在軌面的高度）
            foreach (int r in new[] { -1, 1 })
            {
                float rx = Cx(side, -S.TrackCenterX + r * S.RailCenterOffset);
                m.Box(new Vector3(rx - S.RailHeadWidth / 2f, Cy(S.RailTopY - S.RailHeight), z0), new Vector3(rx + S.RailHeadWidth / 2f, Cy(S.RailTopY), z1),
                    U(TrainSwatch.RailTop), TrainMesh.Faces.PosY | TrainMesh.Faces.PosX | TrainMesh.Faces.NegX);
            }

            // 圍牆和燈箱（只有顏色，沒有任何文字）：每 9 公尺一面
            const float wallX = 10f;
            const float wallTop = 0.6f;
            m.RectX(Cx(side, -wallX), Cy(S.FormationY), Cy(wallTop), z0, z1, -side, U(TrainSwatch.BoundaryWall));
            m.RectY(Cy(wallTop), Cx(side, -wallX + 0.1f), Cx(side, -wallX - 0.1f), z0, z1, 1, U(TrainSwatch.BoundaryWall));
            TrainSwatch[] ads = { TrainSwatch.AdBlue, TrainSwatch.AdWarm, TrainSwatch.AdGreen };
            int n = 0;
            for (float z = -half + 4f; z <= half - 2f; z += 9f, n++)
            {
                const float w = 3.6f, h = 1.3f, bottom = 0.25f;
                float face = -wallX + 0.26f;
                BoxBetween(m, Cx(side, face - 0.17f), Cx(side, face), Cy(bottom - 0.06f), Cy(bottom + h + 0.06f), z - w / 2f - 0.06f, z + w / 2f + 0.06f, TrainSwatch.AdFrame,
                    TrainMesh.Faces.All & ~TrainMesh.Faces.NegY);
                m.RectX(Cx(side, face + 0.004f), Cy(bottom), Cy(bottom + h), z - w / 2f, z + w / 2f, -side, U(ads[n % ads.Length]));
            }
        }

        /// <summary>兩個 x、兩個 y、兩個 z 之間的方塊（不管大小順序）。</summary>
        static void BoxBetween(TrainMesh m, float xa, float xb, float ya, float yb, float za, float zb, TrainSwatch swatch, TrainMesh.Faces faces = TrainMesh.Faces.NoBottom)
        {
            m.Box(new Vector3(Mathf.Min(xa, xb), Mathf.Min(ya, yb), Mathf.Min(za, zb)), new Vector3(Mathf.Max(xa, xb), Mathf.Max(ya, yb), Mathf.Max(za, zb)), U(swatch), faces);
        }
    }
}
