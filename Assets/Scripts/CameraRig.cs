using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horde
{
    // RTS camera: this transform is the point on the ground being looked at. A Cinemachine camera
    // follows it from a fixed angle; zoom changes the follow distance, shake goes through Impulse.
    public class CameraRig : MonoBehaviour
    {
        public float yaw = 8f, pitch = 56f;
        public bool street;
        float pitchTarget = 56f, savedDistance = 80f, fov = 30f;
        Transform vcamT;
        public float distance = 75f, minDistance = 24f, maxDistance = 240f;
        public bool inputEnabled;
        public bool drift;

        Game game;
        CinemachineCamera vcam;
        CinemachineFollow follow;
        CinemachineImpulseSource impulse;
        float targetDistance;
        Vector3 driftCenter;
        float driftAngle;
        bool dragging;
        Vector3 dragAnchor;

        public float Zoom01 { get { return Mathf.InverseLerp(minDistance, maxDistance, distance); } }
        // The way the view faces at the start of a run, which the compass calls north.
        public const float NorthYaw = 8f;
        float yawTo = float.NaN;
        Vector3 glideFrom, glideTo;
        float glide = 1f, glideTime = 0.2f;

        // Turns the view back to how it faced at the start.
        public void North() { yawTo = NorthYaw; }

        // Slides the view by this much over a moment, so a card does not cover what it is about.
        public void GlideBy(Vector3 d, float time)
        {
            glideFrom = transform.position;
            glideTo = transform.position + new Vector3(d.x, 0, d.z);
            glide = 0;
            glideTime = Mathf.Max(0.01f, time);
        }

        // A finger held near the edge of the screen while it draws pushes the view that way.
        public void Push(Vector2 dir, float dt)
        {
            if (!inputEnabled) return;
            Vector3 d = Quaternion.Euler(0, yaw, 0) * new Vector3(dir.x, 0, dir.y);
            transform.position += d * (distance * 0.9f + 14f) * dt;
        }

        public void Init(Game g, Camera cam)
        {
            game = g;
            targetDistance = distance;
            if (cam.GetComponent<CinemachineBrain>() == null) cam.gameObject.AddComponent<CinemachineBrain>();
            cam.nearClipPlane = 2f;
            cam.farClipPlane = 1400f;

            var go = new GameObject("RTS Camera");
            go.transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            vcamT = go.transform;
            vcam = go.AddComponent<CinemachineCamera>();
            vcam.Follow = transform;
            var lens = vcam.Lens;
            lens.FieldOfView = 30f;
            lens.NearClipPlane = 2f;
            lens.FarClipPlane = 1400f;
            vcam.Lens = lens;
            follow = go.AddComponent<CinemachineFollow>();
            follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            follow.TrackerSettings.PositionDamping = new Vector3(0.12f, 0.12f, 0.12f);
            follow.FollowOffset = Offset();
            go.AddComponent<CinemachineImpulseListener>();

            impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion;
            impulse.ImpulseDefinition.ImpulseDuration = 0.4f;
        }

        Vector3 Offset()
        {
            return Quaternion.Euler(pitch, yaw, 0) * new Vector3(0, 0, -distance);
        }

        public void Focus(Vector3 p, float dist)
        {
            transform.position = new Vector3(p.x, 0, p.z);
            targetDistance = dist;
            driftCenter = transform.position;
        }

        // Street view: a low, close camera for watching the fight from ground level.
        public void ToggleStreet()
        {
            street = !street;
            if (street)
            {
                savedDistance = targetDistance;
                pitchTarget = 20f;
                minDistance = 7f;
                targetDistance = 26f;
            }
            else
            {
                pitchTarget = 56f;
                minDistance = 24f;
                targetDistance = Mathf.Max(60f, savedDistance);
            }
        }

        // What fingers ask for.
        public void ZoomBy(float k) { targetDistance = distance = Mathf.Clamp(distance * k, minDistance, street ? 80f : maxDistance); }
        public void TurnBy(float degrees) { yaw -= degrees; yawTo = float.NaN; }
        public void PanBy(Vector2 from, Vector2 to)
        {
            if (!inputEnabled || !game.GroundPoint(from, out Vector3 a) || !game.GroundPoint(to, out Vector3 b)) return;
            Vector3 d = Vector3.ClampMagnitude(a - b, distance);
            transform.position += new Vector3(d.x, 0, d.z);
        }

        public void MoveTo(Vector3 p)
        {
            transform.position = new Vector3(p.x, 0, p.z);
        }

        public void Shake(float force, Vector3 at)
        {
            float d = Vector3.Distance(at, transform.position);
            float k = Mathf.Clamp01(1f - d / (90f + distance));
            if (k <= 0.01f) return;
            impulse.GenerateImpulse(Random.onUnitSphere * force * k * distance * 0.022f);
        }

        void Update()
        {
            if (game == null) return;
            float dt = Time.unscaledDeltaTime;
            if (drift)
            {
                driftAngle += dt * 0.05f;
                transform.position = driftCenter + new Vector3(Mathf.Cos(driftAngle) * 26f, 0, Mathf.Sin(driftAngle) * 18f);
            }
            else if (inputEnabled && !Game.Covered)
            {
                var k = Keyboard.current;
                var m = Mouse.current;
                Vector2 move = Vector2.zero;
                if (k != null)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) move.y += 1;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) move.y -= 1;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) move.x += 1;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) move.x -= 1;
                    if (k.qKey.isPressed || k.eKey.isPressed) yawTo = float.NaN;
                    if (k.qKey.isPressed) yaw -= 80f * dt;
                    if (k.eKey.isPressed) yaw += 80f * dt;
                }
                if (m != null && !Ui.Touch)
                {
                    Vector2 mp = m.position.ReadValue();
                    bool inside = mp.x >= 0 && mp.y >= 0 && mp.x <= Screen.width && mp.y <= Screen.height;
                    if (Screen.fullScreen && inside)
                    {
                        if (mp.x < 6) move.x -= 1;
                        if (mp.x > Screen.width - 6) move.x += 1;
                        if (mp.y < 6) move.y -= 1;
                        if (mp.y > Screen.height - 6) move.y += 1;
                    }
                    float scroll = m.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f && inside && !game.hud.PointerOverUi())
                        targetDistance = Mathf.Clamp(targetDistance * (scroll > 0 ? 0.86f : 1.16f), minDistance, street ? 80f : maxDistance);

                    // Middle mouse: grab the ground and drag it.
                    if (m.middleButton.wasPressedThisFrame && game.GroundPoint(mp, out dragAnchor)) dragging = true;
                    if (!m.middleButton.isPressed) dragging = false;
                    if (dragging && game.GroundPoint(mp, out Vector3 now))
                        transform.position += dragAnchor - now;
                }
                if (move != Vector2.zero)
                {
                    Quaternion q = Quaternion.Euler(0, yaw, 0);
                    Vector3 dir = q * new Vector3(move.x, 0, move.y).normalized;
                    transform.position += dir * (distance * 0.9f + 14f) * dt;
                }
                Vector3 p = transform.position;
                float lim = MapGrid.Half - 6f;
                transform.position = new Vector3(Mathf.Clamp(p.x, -lim, lim), 0, Mathf.Clamp(p.z, -lim, lim));
            }
            if (glide < 1f)
            {
                glide = Mathf.Min(1f, glide + dt / glideTime);
                float k = 1f - (1f - glide) * (1f - glide);
                transform.position = Vector3.Lerp(glideFrom, glideTo, k);
            }
            if (!float.IsNaN(yawTo))
            {
                yaw = Mathf.MoveTowardsAngle(yaw, yawTo, Mathf.Max(60f, Mathf.Abs(Mathf.DeltaAngle(yaw, yawTo)) * 6f) * dt);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, yawTo)) < 0.05f) { yaw = yawTo; yawTo = float.NaN; }
            }
            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-9f * dt));
            pitch = Mathf.Lerp(pitch, pitchTarget, 1f - Mathf.Exp(-6f * dt));
            fov = Mathf.Lerp(fov, street ? 46f : 30f, 1f - Mathf.Exp(-6f * dt));
            vcamT.rotation = Quaternion.Euler(pitch, yaw, 0);
            var lens = vcam.Lens;
            lens.FieldOfView = fov;
            vcam.Lens = lens;
            follow.FollowOffset = Offset();
        }
    }
}
