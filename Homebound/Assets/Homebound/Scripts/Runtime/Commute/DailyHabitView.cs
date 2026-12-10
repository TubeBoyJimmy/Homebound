using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 她今天在做的那一件小事的樣子（第八批 W4-A daily）：拿著的東西（罐子、鑰匙、文庫本）、兩隻手在胸前搓著、看著某個地方（海報、窗外、門上的路線圖）。
    /// 掛在地點底下：換地點時跟著地點一起刪掉，刪掉時把她手上的東西收掉、視線還原（<see cref="End"/>）。
    /// 用 Characters 的兩個掛勾：<see cref="CharacterHold"/>（手上拿著這個東西）、<see cref="CharacterGaze.FocusPoint"/>（現在看向這個點）。
    /// 沒有模型（膠囊）時：東西放在膠囊前面、看的方向用轉身表現（只有看海報時轉身）。只改外觀，不碰任何數值。
    /// </summary>
    public sealed class DailyHabitView : MonoBehaviour
    {
        public const string ObjectName = "日常・她在做的小事";

        GameObject _prop;
        Vector3? _focus;
        Transform _focusFollow;
        Quaternion _herRotation;
        bool _turned;

        public HabitInfo Habit { get; private set; }
        public CharacterActor Heroine { get; private set; }
        /// <summary>她拿著的東西（罐子、鑰匙、文庫本）；沒有是 null。</summary>
        public GameObject Prop => _prop;
        /// <summary>她現在看的那一點（世界座標）；沒有是 null。</summary>
        public Vector3? FocusPoint => _focusFollow != null ? _focusFollow.position : _focus;
        public bool Ended { get; private set; }

        /// <summary>在這個地點開始她今天的那一件小事。</summary>
        public static DailyHabitView Begin(LocationRoot location, HabitInfo habit, CharacterActor heroine)
        {
            if (location == null || habit == null || heroine == null) return null;
            var go = new GameObject(ObjectName);
            go.transform.SetParent(location.transform, false);
            var view = go.AddComponent<DailyHabitView>();
            view.Setup(location, habit, heroine);
            return view;
        }

        void Setup(LocationRoot location, HabitInfo habit, CharacterActor heroine)
        {
            Habit = habit;
            Heroine = heroine;
            CharacterHold hold = CharacterHold.On(heroine);
            switch (habit.Pose)
            {
                case HabitPose.HoldCan:
                    _prop = DailyProps.Can(heroine.transform, DailyDrinks.Cocoa);
                    hold.Hold(_prop.transform, twoHands: true);
                    break;
                case HabitPose.RubHands:
                    hold.HandsTogether();
                    break;
                case HabitPose.Keys:
                    _prop = DailyProps.Keys(heroine.transform);
                    hold.Hold(_prop.transform, twoHands: false);
                    _focusFollow = _prop.transform;
                    break;
                case HabitPose.Book:
                    // 封面朝外（玩家看得到色塊），上緣往她那邊倒：她低頭在看
                    _prop = DailyProps.Paperback(heroine.transform);
                    hold.Hold(_prop.transform, twoHands: true, tilt: Quaternion.Euler(-40f, 0f, 0f));
                    _focusFollow = _prop.transform;
                    break;
                case HabitPose.Poster:
                    Vector3 poster = location.transform.TransformPoint(DailySpec.PosterCenter(PosterIndex(habit.Poster)));
                    TurnTowards(poster);
                    _focus = poster;
                    break;
                case HabitPose.Window:
                    _focus = WindowPoint(location, heroine);
                    break;
                case HabitPose.RouteMap:
                    _focus = RouteMapPoint(location, heroine);
                    break;
            }
            // 她專心在做她的事：你看她一會兒、被她注意到之前，她不會一看就轉過來（注意到之後由通勤流程讓她看回來）
            if (heroine.Gaze != null) heroine.Gaze.IgnoreViewer = true;
            ApplyFocus();
        }

        /// <summary>她注意到你在看了（觀察之後）：之後照原本的視線系統，會看回你。</summary>
        public void Noticed()
        {
            if (Heroine != null && Heroine.Gaze != null) Heroine.Gaze.IgnoreViewer = false;
        }

        /// <summary>海報在牆上的第幾格（水母、電影、冬裝）。</summary>
        public static int PosterIndex(string poster) => poster == DailyLife.PosterJelly ? 0 : poster == DailyLife.PosterDuskFilm ? 1 : 2;

        /// <summary>站著的時候轉身面向那一點（只轉水平方向）；坐著不轉。</summary>
        void TurnTowards(Vector3 point)
        {
            if (Heroine.Body != null && Heroine.Body.IsSeated) return;
            Vector3 d = point - Heroine.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            _herRotation = Heroine.transform.rotation;
            _turned = true;
            Heroine.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        /// <summary>
        /// 車窗外的一點：坐著時看對面的窗（長椅面向走道，對面那一排窗）；站著時看離她近的那一側的窗。高度在窗的中間，往外 2 公尺。
        /// </summary>
        static Vector3 WindowPoint(LocationRoot location, CharacterActor heroine)
        {
            Transform car = location.transform;
            Vector3 local = car.InverseTransformPoint(heroine.transform.position);
            float y = (TrainCarSpec.WindowBottom + TrainCarSpec.WindowTop) / 2f;
            if (heroine.Body != null && heroine.Body.IsSeated)
            {
                Vector3 across = car.InverseTransformDirection(heroine.transform.forward);
                float side = across.x >= 0f ? 1f : -1f;
                return car.TransformPoint(new Vector3(side * (TrainCarSpec.HalfWidth + 2f), y, local.z + 0.6f));
            }
            float near = local.x >= 0f ? 1f : -1f;
            return car.TransformPoint(new Vector3(near * (TrainCarSpec.HalfWidth + 2f), y, local.z + 0.4f));
        }

        /// <summary>離她最近的那一道門上方的路線圖（門的上緣再高 15 公分；她站的那一側）。</summary>
        static Vector3 RouteMapPoint(LocationRoot location, CharacterActor heroine)
        {
            Transform car = location.transform;
            Vector3 local = car.InverseTransformPoint(heroine.transform.position);
            float doorZ = TrainCarSpec.DoorCenters[0];
            foreach (float z in TrainCarSpec.DoorCenters)
                if (Mathf.Abs(z - local.z) < Mathf.Abs(doorZ - local.z)) doorZ = z;
            float side = local.x >= 0f ? 1f : -1f;
            if (heroine.Body != null && heroine.Body.IsSeated) side = -side;
            return car.TransformPoint(new Vector3(side * (TrainCarSpec.HalfWidth - 0.05f), TrainCarSpec.DoorHeight + 0.15f, doorZ));
        }

        void LateUpdate()
        {
            if (!Ended) ApplyFocus();
        }

        void ApplyFocus()
        {
            if (Heroine == null || Heroine.Gaze == null) return;
            Heroine.Gaze.FocusPoint = FocusPoint;
        }

        /// <summary>這件小事結束了（她收起鑰匙、闔上書、喝完了、轉回來）：東西收掉、手放開、視線和朝向還原。可以重複呼叫。</summary>
        public void End()
        {
            if (Ended) return;
            Ended = true;
            if (Heroine != null)
            {
                CharacterHold hold = Heroine.GetComponent<CharacterHold>();
                if (hold != null && (hold.Prop == null || (_prop != null && hold.Prop == _prop.transform))) hold.Release();
                if (Heroine.Gaze != null)
                {
                    Heroine.Gaze.FocusPoint = null;
                    Heroine.Gaze.IgnoreViewer = false;
                }
                if (_turned) Heroine.transform.rotation = _herRotation;
            }
            if (_prop != null)
            {
                if (Application.isPlaying) Destroy(_prop);
                else DestroyImmediate(_prop);
            }
            _prop = null;
            _focus = null;
            _focusFollow = null;
        }

        void OnDestroy()
        {
            End();
        }
    }
}
