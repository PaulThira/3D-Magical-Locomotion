using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using TrackedPoseDriver = UnityEngine.InputSystem.XR.TrackedPoseDriver;

namespace MagicalLocomotion
{
    /// <summary>
    /// Minimal XR rig built only on the Input System + OpenXR (no XR Interaction Toolkit needed):
    ///
    ///   Player Rig (CharacterController, this)       feet / play-space origin
    ///     Camera Offset
    ///       Main Camera   (TrackedPoseDriver: HMD)
    ///       Left Hand     (TrackedPoseDriver: grip pose)   holds the wheel
    ///       Right Hand    (TrackedPoseDriver: grip pose)   holds the staff
    ///       Right Aim     (pointer pose, falls back to grip) aiming direction for spells
    ///
    /// Without a headset it becomes a desktop first-person rig (mouse look).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerRig : MonoBehaviour
    {
        public const float DesktopEyeHeight = 1.65f;

        public Transform CameraOffset { get; private set; }
        public Camera Camera { get; private set; }
        public Transform Head { get; private set; }
        public Transform LeftHand { get; private set; }
        public Transform RightHand { get; private set; }
        public Transform RightAim { get; private set; }
        public CharacterController Controller { get; private set; }
        public bool XRActive { get; private set; }

        MagicInput input;
        TrackedPoseDriver headDriver, leftDriver, rightDriver;
        InputAction aimPos, aimRot;
        float pitch;
        float xrCheckTimer = 4f;

        public void Init(MagicInput magicInput, bool postProcessing)
        {
            input = magicInput;
            gameObject.layer = 2; // "Ignore Raycast": spell rays never hit the player's own capsule

            Controller = gameObject.AddComponent<CharacterController>();
            Controller.radius = 0.25f;
            Controller.height = 1.7f;
            Controller.center = new Vector3(0, 0.85f, 0);
            Controller.stepOffset = 0.35f;
            Controller.slopeLimit = 50f;
            Controller.skinWidth = 0.04f;
            Controller.minMoveDistance = 0f;

            CameraOffset = new GameObject("Camera Offset").transform;
            CameraOffset.SetParent(transform, false);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(CameraOffset, false);
            Camera = camGo.AddComponent<Camera>();
            Camera.nearClipPlane = 0.02f;
            Camera.farClipPlane = 1500f;
            Camera.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = postProcessing;
            Head = camGo.transform;

            LeftHand = new GameObject("Left Hand").transform;
            LeftHand.SetParent(CameraOffset, false);
            RightHand = new GameObject("Right Hand").transform;
            RightHand.SetParent(CameraOffset, false);
            RightAim = new GameObject("Right Aim").transform;
            RightAim.SetParent(CameraOffset, false);

            headDriver = AddDriver(camGo, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");
            leftDriver = AddDriver(LeftHand.gameObject, "<XRController>{LeftHand}/devicePosition", "<XRController>{LeftHand}/deviceRotation", "<XRController>{LeftHand}/trackingState");
            rightDriver = AddDriver(RightHand.gameObject, "<XRController>{RightHand}/devicePosition", "<XRController>{RightHand}/deviceRotation", "<XRController>{RightHand}/trackingState");

            aimPos = new InputAction("AimPos", InputActionType.Value, "<XRController>{RightHand}/pointerPosition", expectedControlType: "Vector3");
            aimRot = new InputAction("AimRot", InputActionType.Value, "<XRController>{RightHand}/pointerRotation", expectedControlType: "Quaternion");
            aimPos.Enable();
            aimRot.Enable();

            SetXR(false);
        }

        static TrackedPoseDriver AddDriver(GameObject go, string pos, string rot, string state)
        {
            var d = go.AddComponent<TrackedPoseDriver>();
            d.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            d.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            d.positionInput = new InputActionProperty(new InputAction(go.name + " Pos", InputActionType.Value, pos, expectedControlType: "Vector3"));
            d.rotationInput = new InputActionProperty(new InputAction(go.name + " Rot", InputActionType.Value, rot, expectedControlType: "Quaternion"));
            d.trackingStateInput = new InputActionProperty(new InputAction(go.name + " State", InputActionType.Value, state, expectedControlType: "Integer"));
            return d;
        }

        void SetXR(bool on)
        {
            XRActive = on;
            input.XRActive = on;
            headDriver.enabled = on;
            leftDriver.enabled = on;
            rightDriver.enabled = on;
            CameraOffset.localPosition = on ? Vector3.zero : new Vector3(0, DesktopEyeHeight, 0);
            if (on)
            {
                Head.localPosition = new Vector3(0, DesktopEyeHeight, 0); // until the first tracked pose arrives
                Cursor.lockState = CursorLockMode.None;
                TrySetFloorOrigin();
            }
            else
            {
                Head.localPosition = Vector3.zero;
                Head.localRotation = Quaternion.identity;
            }
        }

        static void TrySetFloorOrigin()
        {
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var s in subsystems)
                s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
        }

        void Update()
        {
            // OpenXR may start a moment after the scene; poll for a few seconds.
            if (!XRActive && xrCheckTimer > 0f)
            {
                xrCheckTimer -= Time.unscaledDeltaTime;
                if (XRSettings.isDeviceActive) SetXR(true);
            }

            if (XRActive) UpdateXR();
            else UpdateDesktop();
        }

        void UpdateXR()
        {
            if (input.SnapTurn != 0)
                transform.RotateAround(Head.position, Vector3.up, input.SnapTurn * 30f);

            // Prefer the controller's pointer pose for aiming; fall back to the grip pose.
            if (aimRot.controls.Count > 0 && aimPos.controls.Count > 0)
            {
                RightAim.localPosition = aimPos.ReadValue<Vector3>();
                RightAim.localRotation = aimRot.ReadValue<Quaternion>();
            }
            else
            {
                RightAim.SetPositionAndRotation(RightHand.position, RightHand.rotation);
            }
        }

        /// <summary>Desktop: look straight ahead (no pitch), e.g. so a panel opened in front of you is centred.</summary>
        public void LevelView()
        {
            pitch = 0f;
            Head.localRotation = Quaternion.identity;
        }

        void UpdateDesktop()
        {
            Vector2 look = input.LookDelta;
            transform.Rotate(0f, look.x, 0f, Space.World);
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            Head.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            // Virtual hands floating in front of the camera.
            Quaternion rot = Head.rotation;
            RightHand.SetPositionAndRotation(Head.TransformPoint(new Vector3(0.24f, -0.26f, 0.42f)), rot * Quaternion.Euler(-6f, -4f, 0f));
            LeftHand.SetPositionAndRotation(Head.TransformPoint(new Vector3(-0.24f, -0.28f, 0.45f)), rot * Quaternion.Euler(-20f, 10f, 0f));
            RightAim.SetPositionAndRotation(RightHand.position, rot);
        }

        /// <summary>Keeps the capsule under the headset when the user walks around the play space.</summary>
        public void SyncCollider()
        {
            Vector3 local = transform.InverseTransformPoint(Head.position);
            float height = Mathf.Clamp(local.y + 0.1f, 1.0f, 2.2f);
            Controller.height = height;
            Controller.center = new Vector3(local.x, height * 0.5f + Controller.skinWidth, local.z);
        }

        /// <summary>World position of the bottom of the capsule.</summary>
        public Vector3 Feet => transform.TransformPoint(new Vector3(Controller.center.x, 0f, Controller.center.z));

        public Vector3 BodyCenter => transform.TransformPoint(Controller.center);

        /// <summary>Moves the rig so the user's feet end up at <paramref name="feet"/>.</summary>
        public void TeleportFeetTo(Vector3 feet)
        {
            bool was = Controller.enabled;
            Controller.enabled = false;
            transform.position += feet - Feet;
            Controller.enabled = was;
        }

        void OnDestroy()
        {
            aimPos?.Dispose();
            aimRot?.Dispose();
        }
    }
}
