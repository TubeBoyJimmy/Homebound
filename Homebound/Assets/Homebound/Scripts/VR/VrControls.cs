using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using Homebound.Interaction;

namespace Homebound.VR
{
    /// <summary>
    /// VR 的輸入綁定（Input System 的動作直接寫在程式裡，不依賴範例的輸入設定檔）。
    /// 按鍵用 XRController 的「用途」（usage）或通用的控制名稱綁定：OpenXR 的 Valve Index、HTC Vive、Oculus Touch、
    /// Khronos Simple 手把和 XRI 的模擬手把都對得上。Steam Frame 的手把由 SteamVR 對應到其中一種（§6 U1，實際是哪一種看手腕面板）。
    /// </summary>
    public static class VrBindings
    {
        public static string HandUsage(HandSide side) => side == HandSide.Left ? "{LeftHand}" : "{RightHand}";

        /// <summary>頭盔的位置、旋轉、追蹤狀態。</summary>
        public const string HeadPosition = "<XRHMD>/centerEyePosition";
        public const string HeadRotation = "<XRHMD>/centerEyeRotation";
        public const string HeadTrackingState = "<XRHMD>/trackingState";

        /// <summary>手把握把的位置（OpenXR 的 grip pose）。</summary>
        public static string DevicePosition(HandSide side) => $"<XRController>{HandUsage(side)}/devicePosition";
        public static string DeviceRotation(HandSide side) => $"<XRController>{HandUsage(side)}/deviceRotation";
        public static string TrackingState(HandSide side) => $"<XRController>{HandUsage(side)}/trackingState";

        /// <summary>手把指向的位置（OpenXR 的 aim pose；XRI 的模擬手把沒有，這時改用握把的方向）。</summary>
        public static string AimPosition(HandSide side) => $"<XRController>{HandUsage(side)}/pointerPosition";
        public static string AimRotation(HandSide side) => $"<XRController>{HandUsage(side)}/pointerRotation";

        /// <summary>搖桿（Vive 是觸控板）。</summary>
        public static string Stick(HandSide side) => $"<XRController>{HandUsage(side)}/{{Primary2DAxis}}";

        /// <summary>建一個只有一個綁定的動作。</summary>
        public static InputAction Action(string name, InputActionType type, string binding, string expectedControlType = null)
        {
            var action = new InputAction(name, type, binding, expectedControlType: expectedControlType);
            return action;
        }

        /// <summary>讓 Tracked Pose Driver（Input System）照著頭盔或手把移動。動作由它自己啟用。</summary>
        public static TrackedPoseDriver AddPoseDriver(GameObject go, string position, string rotation, string trackingState)
        {
            var driver = go.AddComponent<TrackedPoseDriver>();
            driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            driver.positionInput = new InputActionProperty(Action(go.name + " 位置", InputActionType.Value, position, "Vector3"));
            driver.rotationInput = new InputActionProperty(Action(go.name + " 旋轉", InputActionType.Value, rotation, "Quaternion"));
            driver.trackingStateInput = new InputActionProperty(Action(go.name + " 追蹤狀態", InputActionType.Value, trackingState, "Integer"));
            return driver;
        }

        /// <summary>給 XRI 移動元件用的搖桿讀取器（直接用 Input System 的動作，元件啟用時會自己啟用它）。</summary>
        public static XRInputValueReader<Vector2> StickReader(string name, HandSide side)
        {
            return new XRInputValueReader<Vector2>(name, XRInputValueReader.InputSourceMode.InputAction)
            {
                inputAction = Action(name, InputActionType.Value, Stick(side), "Vector2"),
            };
        }

        /// <summary>不使用的讀取器（XRI 的移動元件預設兩手都讀，這裡只用一隻手）。</summary>
        public static XRInputValueReader<Vector2> Unused(string name)
        {
            return new XRInputValueReader<Vector2>(name, XRInputValueReader.InputSourceMode.Unused);
        }
    }

    /// <summary>一支手把的按鍵和指向（握把、扳機、A／X、B／Y、指向的位置和方向）。</summary>
    public sealed class VrHandControls : IDisposable
    {
        public readonly InputAction Grip;
        public readonly InputAction Trigger;
        /// <summary>A／X（Vive 是按下觸控板）：坐著時站起來。</summary>
        public readonly InputAction Primary;
        /// <summary>B／Y 或選單鍵：左手用來開關手腕面板。</summary>
        public readonly InputAction Secondary;
        public readonly InputAction AimPosition;
        public readonly InputAction AimRotation;
        /// <summary>手把的追蹤狀態（位置、旋轉有沒有在追蹤）。</summary>
        public readonly InputAction TrackingState;
        /// <summary>
        /// 按下搖桿（左手用來切換走路速度）。用控制名稱 thumbstickClicked 綁：Vive 的觸控板按下已經是「站起來」，不能重複。
        /// XRI 的模擬手把沒有這個名稱，另外綁它的 primary2DAxisClick（測試、模擬用）。
        /// </summary>
        public readonly InputAction StickClick;

        // ---- 手指（只給手的外觀用，見 HandPoseDriver；不送任何意圖）----

        /// <summary>扳機的值（0–1）。Khronos Simple 手把沒有，這時改看 <see cref="Trigger"/> 有沒有按下。</summary>
        public readonly InputAction TriggerValue;
        /// <summary>握把的值（0–1）。沒有的手把改看 <see cref="Grip"/> 有沒有按下。</summary>
        public readonly InputAction GripValue;
        /// <summary>手指碰到扳機（Oculus Touch、Valve Index 有；Steam Frame 在 SteamVR 被當成 Oculus Touch）。</summary>
        public readonly InputAction TriggerTouch;
        /// <summary>
        /// 手碰到握把：只有 Valve 的 Steam Frame 設定檔（com.valvesoftware.openxr.utils，還沒裝）有，用它的控制名稱 gripTouched 綁；
        /// 沒有這個控制的手把綁不到，就不看它。
        /// </summary>
        public readonly InputAction GripTouch;
        /// <summary>
        /// 拇指碰到搖桿、觸控板、A／X、B／Y、Touch 的拇指托（thumbrest），或 Steam Frame 的 shoulder（裝了 Valve 的設定檔才有）。
        /// 用用途（usage）綁，各家手把、XRI 的模擬手把都對得上。
        /// </summary>
        public readonly InputAction ThumbTouch;

        public VrHandControls(HandSide side)
        {
            string hand = VrBindings.HandUsage(side);
            string prefix = side == HandSide.Left ? "左手" : "右手";

            Grip = new InputAction(prefix + "握把", InputActionType.Button);
            Grip.AddBinding($"<XRController>{hand}/{{GripButton}}");

            Trigger = new InputAction(prefix + "扳機", InputActionType.Button);
            Trigger.AddBinding($"<XRController>{hand}/{{TriggerButton}}");
            Trigger.AddBinding($"<KHRSimpleController>{hand}/select");

            // 用控制名稱（不是用途）：Khronos Simple 手把的 select 的用途也是 PrimaryButton，會和扳機重複
            Primary = new InputAction(prefix + "主要按鈕", InputActionType.Button);
            Primary.AddBinding($"<XRController>{hand}/primaryButton");
            Primary.AddBinding($"<ViveController>{hand}/trackpadClicked");

            Secondary = new InputAction(prefix + "次要按鈕", InputActionType.Button);
            Secondary.AddBinding($"<XRController>{hand}/secondaryButton");
            Secondary.AddBinding($"<XRController>{hand}/{{MenuButton}}");

            AimPosition = VrBindings.Action(prefix + "指向位置", InputActionType.Value, VrBindings.AimPosition(side), "Vector3");
            AimRotation = VrBindings.Action(prefix + "指向旋轉", InputActionType.Value, VrBindings.AimRotation(side), "Quaternion");
            TrackingState = VrBindings.Action(prefix + "追蹤狀態", InputActionType.Value, VrBindings.TrackingState(side), "Integer");
            StickClick = new InputAction(prefix + "按下搖桿", InputActionType.Button);
            StickClick.AddBinding($"<XRController>{hand}/thumbstickClicked");
            StickClick.AddBinding($"<XRSimulatedController>{hand}/primary2DAxisClick");

            TriggerValue = VrBindings.Action(prefix + "扳機的值", InputActionType.Value, $"<XRController>{hand}/{{Trigger}}", "Axis");
            GripValue = VrBindings.Action(prefix + "握把的值", InputActionType.Value, $"<XRController>{hand}/{{Grip}}", "Axis");
            TriggerTouch = new InputAction(prefix + "碰到扳機", InputActionType.Button);
            TriggerTouch.AddBinding($"<XRController>{hand}/{{TriggerTouch}}");
            GripTouch = new InputAction(prefix + "碰到握把", InputActionType.Button);
            GripTouch.AddBinding($"<XRController>{hand}/gripTouched");
            ThumbTouch = new InputAction(prefix + "拇指碰到按鍵", InputActionType.Button);
            ThumbTouch.AddBinding($"<XRController>{hand}/{{Primary2DAxisTouch}}");
            ThumbTouch.AddBinding($"<XRController>{hand}/{{Secondary2DAxisTouch}}");
            ThumbTouch.AddBinding($"<XRController>{hand}/{{PrimaryTouch}}");
            ThumbTouch.AddBinding($"<XRController>{hand}/{{SecondaryTouch}}");
            ThumbTouch.AddBinding($"<XRController>{hand}/{{ThumbrestTouch}}");
            ThumbTouch.AddBinding($"<XRController>{hand}/shoulderTouched");
        }

        /// <summary>
        /// 手指的輸入（給 <see cref="HandPoseDriver"/>）：直接讀綁到的控制現在的值，不看動作的階段
        /// （和 VrHand.ReadButtons 同樣的理由：XR 手把在畫面繪製前也會更新）。沒有綁到手把時全部是 0／沒碰到。
        /// </summary>
        public HandPoseInputs ReadFingers()
        {
            float trigger = TriggerValue.controls.Count > 0 ? MaxValue(TriggerValue) : AnyPressed(Trigger) ? 1f : 0f;
            float grip = GripValue.controls.Count > 0 ? MaxValue(GripValue) : AnyPressed(Grip) ? 1f : 0f;
            return new HandPoseInputs
            {
                Trigger = trigger,
                TriggerTouched = AnyPressed(TriggerTouch),
                Grip = grip,
                HasGripTouch = GripTouch.controls.Count > 0,
                GripTouched = AnyPressed(GripTouch),
                ThumbTouched = AnyPressed(ThumbTouch),
            };
        }

        /// <summary>綁到的控制裡，有沒有任何一個現在是按著（碰著）的。</summary>
        static bool AnyPressed(InputAction action)
        {
            foreach (InputControl control in action.controls)
            {
                if (control is UnityEngine.InputSystem.Controls.ButtonControl button ? button.isPressed : control.EvaluateMagnitude() >= 0.5f)
                    return true;
            }
            return false;
        }

        /// <summary>綁到的數值控制裡最大的值（0–1）。</summary>
        static float MaxValue(InputAction action)
        {
            float max = 0f;
            foreach (InputControl control in action.controls)
                if (control is InputControl<float> axis) max = Mathf.Max(max, axis.ReadValue());
            return Mathf.Clamp01(max);
        }

        /// <summary>有沒有綁到這隻手的手把（還沒連上、測試沒有放手把時是 false）。</summary>
        public bool IsBound => TrackingState.controls.Count > 0;

        /// <summary>
        /// 綁到的手把現在有沒有在追蹤位置：追蹤狀態沒有「位置」時就是沒有追蹤（頭盔拿下來時）。
        /// 直接讀手把的數值，不看動作的階段。沒有綁到手把時是 false；這時要不要當作有追蹤由 <see cref="VrHand.IsTracked"/> 決定。
        /// </summary>
        public bool IsTracked => IsBound && TrackingState.controls[0] is InputControl<int> state
            && (state.ReadValue() & (int)UnityEngine.XR.InputTrackingState.Position) != 0;

        /// <summary>這支手把有沒有回報指向的位置（OpenXR 的 aim pose）。</summary>
        public bool HasAimPose => AimPosition.controls.Count > 0 && AimRotation.controls.Count > 0;

        public void Enable()
        {
            Grip.Enable();
            Trigger.Enable();
            Primary.Enable();
            Secondary.Enable();
            AimPosition.Enable();
            AimRotation.Enable();
            TrackingState.Enable();
            StickClick.Enable();
            TriggerValue.Enable();
            GripValue.Enable();
            TriggerTouch.Enable();
            GripTouch.Enable();
            ThumbTouch.Enable();
        }

        public void Disable()
        {
            Grip.Disable();
            Trigger.Disable();
            Primary.Disable();
            Secondary.Disable();
            AimPosition.Disable();
            AimRotation.Disable();
            TrackingState.Disable();
            StickClick.Disable();
            TriggerValue.Disable();
            GripValue.Disable();
            TriggerTouch.Disable();
            GripTouch.Disable();
            ThumbTouch.Disable();
        }

        public void Dispose()
        {
            Grip.Dispose();
            Trigger.Dispose();
            Primary.Dispose();
            Secondary.Dispose();
            AimPosition.Dispose();
            AimRotation.Dispose();
            TrackingState.Dispose();
            StickClick.Dispose();
            TriggerValue.Dispose();
            GripValue.Dispose();
            TriggerTouch.Dispose();
            GripTouch.Dispose();
            ThumbTouch.Dispose();
        }
    }
}
