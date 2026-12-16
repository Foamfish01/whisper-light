using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const float WalkSpeed = 3f;
        private const float CrouchSpeed = 1.65f;
        private const float SprintSpeed = 5.1f;
        private const float SprintRecovery = 12f;
        private const float JumpHeight = 1.20f;
        private const float RisingGravity = 2.95f;
        private const float FallingGravity = 3.95f;
        private const float ClimbHeight = 1.65f;
        private const float SafeFallDistance = 2f;
        private const float FallDamagePerMeter = 15f;
        private bool trackingFall;
        private Vector3 lastHeadMoveForward;
        private float airbornePeak;
        private readonly RaycastHit[] climbHits = new RaycastHit[12];
        private readonly Collider[] climbOverlaps = new Collider[12];
        private float verticalSpeed;
        private float jumpFloor;
        private bool jumpCanClimb;
        private bool climbing;
        private Vector3 climbTarget;
        private float standingHeight;
        private float standingHeadY;
        private Vector3 standingCenter;
        private bool crouched;
        private float sprintSeconds = 6f;
        internal float SprintStamina => DebugMode ? 1f : sprintSeconds / SprintDuration;
        internal bool DebugMode => Inventory.Unlimited;
        internal bool Flying { get; private set; }
        private const float FlightTapWindow = .32f;
        private float lastFlightTap = float.NegativeInfinity;
        private Vector3 flightVelocity;
        private bool safeDescent, waitForJumpRelease;

        internal void SetDebugMode(bool active)
        {
            if (active == DebugMode) return;
            CancelLanternCharge();
            Inventory.SetDebugPalette(active);
            lastFlightTap = float.NegativeInfinity;
            rechargeUntil = RechargePerSecond = 0f;
            if (active)
            {
                hurtPulse = shakeAmount = 0f;
                lightRecoveryAt = 0f;
            }
            else
            {
                EndLightPreview();
                if (Flying) SetFlying(false);
                else if (!controller.isGrounded) safeDescent = true;
            }
        }

        private void ResetFlight()
        {
            Flying = safeDescent = waitForJumpRelease = false;
            lastFlightTap = float.NegativeInfinity;
            flightVelocity = Vector3.zero;
        }

        private void SetFlying(bool active)
        {
            Flying = active;
            safeDescent = !active && !controller.isGrounded;
            waitForJumpRelease = !active;
            flightVelocity = Vector3.zero;
            verticalSpeed = landingWeight = stepAmplitude = 0f;
            trackingFall = jumpCanClimb = climbing = plungeSpent = plungeLanded = false;
            CancelPlunge();
        }

        private void CheckFlightTap(float now)
        {
            if (now - lastFlightTap > FlightTapWindow)
            {
                lastFlightTap = now;
                return;
            }
            lastFlightTap = float.NegativeInfinity;
            SetFlying(!Flying);
            LastLightSfx.Play(Flying ? "glade_note2" : "glade_note1", .31f);
        }

        private void MoveFlight(Vector3 horizontal, bool up, bool down, bool fast, float dt)
        {
            // Keep the eye level steady. Pitch never forces a climb or a dive.
            float lift = (up ? 1f : 0f) - (down ? 1f : 0f);
            var desired = horizontal * (fast ? 20f : 8f) + Vector3.up * lift * (fast ? 10f : 5f);
            float blend = 1f - Mathf.Exp(-(desired.sqrMagnitude > .001f ? 14f : 25f) * dt);
            flightVelocity = Vector3.Lerp(flightVelocity, desired, blend);
            if (desired.sqrMagnitude < .001f && flightVelocity.sqrMagnitude < .0025f)
                flightVelocity = Vector3.zero;
            CollisionFlags hit = controller.Move(flightVelocity * dt);
            if ((hit & CollisionFlags.Above) != 0 && flightVelocity.y > 0f ||
                (hit & CollisionFlags.Below) != 0 && flightVelocity.y < 0f)
                flightVelocity.y = 0f;
            ApplyWalkingMotion(0f, dt);
        }

        private void MovePlayer(Vector2 move, bool jumpPressed, bool jumpHeld, bool crouchHeld, bool sprintHeld, float dt)
        {
            if (dt <= 0f) return;
            if (DebugMode && jumpPressed) CheckFlightTap(Time.unscaledTime);
            if (waitForJumpRelease)
            {
                waitForJumpRelease = jumpHeld;
                jumpPressed = jumpHeld = false;
            }
            bool canSprint = DebugMode || sprintSeconds > 0f;
            if (!DebugMode)
            {
                float change = sprintHeld ? dt : dt * (SprintDuration / SprintRecovery);
                sprintSeconds = Mathf.MoveTowards(sprintSeconds, sprintHeld ? 0f : SprintDuration, change);
            }
            if (climbing)
            {
                trackingFall = false;
                CancelPlunge();
                AdvanceClimb(dt);
                ApplyWalkingMotion(0f, dt);
                return;
            }

            UpdateCrouch(!Flying && crouchHeld, dt);
            float moveSpeed = WalkSpeed;
            if (crouched) moveSpeed = CrouchSpeed;
            else if (sprintHeld && canSprint) moveSpeed = SprintSpeed;

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            if (useHeadTracking && poseValid)
            {
                Vector3 aim = Vector3.ProjectOnPlane(viewMotion.forward, Vector3.up);
                // A nearly vertical view has no stable ground heading.
                if (aim.sqrMagnitude > 0.0025f) lastHeadMoveForward = aim.normalized;
                if (lastHeadMoveForward != Vector3.zero) forward = lastHeadMoveForward;
                right = Vector3.Cross(Vector3.up, forward);
            }
            else lastHeadMoveForward = forward;

            if (Flying)
            {
                MoveFlight(right * move.x + forward * move.y, jumpHeld, crouchHeld, sprintHeld, dt);
                return;
            }

            bool grounded = controller.isGrounded;
            if (grounded) safeDescent = false;
            bool launch = grounded && !crouched && (jumpPressed || jumpHeld);
            if (launch)
            {
                plungeSpent = false;
                PlayFootfall(.24f);
            }
            if (grounded)
            {
                verticalSpeed = launch ? Mathf.Sqrt(2f * -Physics.gravity.y * RisingGravity * JumpHeight) : -2f;
                jumpCanClimb = launch;
                if (launch) jumpFloor = transform.TransformPoint(controller.center).y - controller.height * 0.5f;
            }
            else
            {
                if (!jumpHeld || crouched) jumpCanClimb = false;
                if (jumpCanClimb && move.y > 0.45f && TryStartClimb(forward))
                {
                    trackingFall = false;
                    LastLightSfx.Play("climb", .50f);
                    AdvanceClimb(dt);
                    ApplyWalkingMotion(0f, dt);
                    return;
                }
            }

            if (plunging) verticalSpeed = -PlungeSpeed;
            Vector3 velocity = (right * move.x + forward * move.y) * (plunging ? 0f : moveSpeed);
            velocity.y = verticalSpeed;
            if (!plunging && (!grounded || launch))
            {
                float gravity = Physics.gravity.y * (verticalSpeed > 0f ? RisingGravity : FallingGravity);
                velocity.y += gravity * dt * 0.5f;
                verticalSpeed += gravity * dt;
                if (safeDescent)
                {
                    verticalSpeed = Mathf.Max(-8f, verticalSpeed);
                    velocity.y = Mathf.Max(-8f, velocity.y);
                }
            }
            Vector3 before = transform.position;
            CollisionFlags collisions = controller.Move(velocity * dt);
            if ((collisions & CollisionFlags.Above) != 0) verticalSpeed = Mathf.Min(0f, verticalSpeed);
            if (plunging && controller.isGrounded) ResolvePlunge();
            Vector3 walked = transform.position - before;
            walked.y = 0f;
            AdvanceFootsteps(walked.magnitude, grounded && controller.isGrounded && !launch &&
                !plungeLanded && move.sqrMagnitude > .001f, sprintHeld && canSprint);
            ApplyWalkingMotion(controller.isGrounded && move.sqrMagnitude > 0f
                ? Mathf.Min(walked.magnitude / dt, moveSpeed) : 0f, dt);
            ResolveLanding(grounded && !launch, before.y);
        }

        private void ResolveLanding(bool startedGrounded, float previousHeight)
        {
            // A plunge ends on the ground by design; the drop itself must not count as a fall.
            if (plungeLanded) { plungeLanded = false; trackingFall = false; return; }
            float height = transform.position.y;
            if (!startedGrounded || !controller.isGrounded)
            {
                if (!trackingFall) airbornePeak = previousHeight;
                trackingFall = true;
                airbornePeak = Mathf.Max(airbornePeak, Mathf.Max(previousHeight, height));
            }
            if (!trackingFall || !controller.isGrounded) return;
            trackingFall = false;

            float drop = airbornePeak - height;
            if (drop > .26f) { landingAge = 0f; landingWeight = Mathf.Clamp01(drop * .58f); }
            if (drop > .26f)
            {
                PlayFootfall(Mathf.Lerp(.29f, .75f, Mathf.InverseLerp(.26f, 2f, drop)));
                if (drop > 1.18f) LastLightSfx.Play("land_body", .38f);
            }
            if (safeDescent) { safeDescent = false; return; }
            float excess = drop - SafeFallDistance;
            if (excess > .01f) ApplyDamage(excess * FallDamagePerMeter);
        }

        private void UpdateCrouch(bool held, float dt)
        {
            if (held != crouched && (held || CanStand()))
            {
                crouched = held;
                float height = crouched ? Mathf.Max(controller.radius * 2f, standingHeight * 0.6f) : standingHeight;
                controller.height = height;
                controller.center = standingCenter - Vector3.up * ((standingHeight - height) * 0.5f);
            }

            Vector3 eye = head.localPosition;
            float targetY = standingHeadY - (standingHeight - controller.height);
            eye.y = Mathf.MoveTowards(eye.y, targetY, dt * 4f);
            head.localPosition = eye;
        }

        private bool CanStand()
        {
            Vector3 crouchTop = transform.TransformPoint(controller.center + Vector3.up * (controller.height * 0.5f - controller.radius));
            Vector3 standingTop = transform.TransformPoint(standingCenter + Vector3.up * (standingHeight * 0.5f - controller.radius));
            return CapsuleClear(crouchTop, standingTop, ProbeRadius);
        }

        private bool TryStartClimb(Vector3 forward)
        {
            Vector3 position = transform.position;
            Vector3 probe = new Vector3(position.x, jumpFloor + 0.42f, position.z);
            if (!Physics.Raycast(probe, forward, out RaycastHit face, controller.radius + 0.46f, ~0, QueryTriggerInteraction.Ignore)
                || Vector3.Dot(face.normal, forward) > -0.65f || Mathf.Abs(face.normal.y) > 0.45f) return false;

            Vector3 topProbe = face.point + forward * (controller.radius + 0.16f);
            topProbe.y = jumpFloor + ClimbHeight + 0.025f;
            if (!Physics.Raycast(topProbe, Vector3.down, out RaycastHit top, ClimbHeight - 0.42f, ~0, QueryTriggerInteraction.Ignore)
                || top.normal.y < Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad)) return false;

            float footOffset = transform.TransformVector(controller.center).y - controller.height * 0.5f;
            Vector3 landing = top.point + Vector3.up * (0.10f - footOffset);
            Vector3 lift = new Vector3(position.x, Mathf.Max(position.y, landing.y), position.z);
            landing.y = lift.y;
            if (!Fits(landing) || Blocked(position, lift) || Blocked(lift, landing)) return false;

            climbTarget = landing;
            climbing = true;
            jumpCanClimb = false;
            verticalSpeed = 0f;
            return true;
        }

        private void AdvanceClimb(float dt)
        {
            Vector3 position = transform.position;
            Vector3 destination = position.y + 0.02f < climbTarget.y
                ? new Vector3(position.x, climbTarget.y, position.z) : climbTarget;
            Vector3 motion = Vector3.ClampMagnitude(destination - position, 4f * dt);
            controller.Move(motion);
            if ((transform.position - climbTarget).sqrMagnitude < 0.0025f
                || Vector3.Dot(transform.position - position, motion) < motion.sqrMagnitude * 0.2f)
                climbing = false;
        }

        private bool Fits(Vector3 position)
        {
            Capsule(position, out Vector3 bottom, out Vector3 top, out float radius);
            return CapsuleClear(bottom, top, radius);
        }

        private bool CapsuleClear(Vector3 bottom, Vector3 top, float radius)
        {
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, climbOverlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == climbOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (climbOverlaps[i] != controller) return false;
            return true;
        }

        private bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 displacement = to - from;
            float distance = displacement.magnitude;
            if (distance < 0.001f) return false;
            Capsule(from, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, displacement / distance, climbHits, distance, ~0, QueryTriggerInteraction.Ignore);
            if (count == climbHits.Length) return true;
            for (int i = 0; i < count; i++)
                if (climbHits[i].collider != controller) return true;
            return false;
        }

        private float ProbeRadius => controller.radius - Mathf.Min(0.025f, controller.skinWidth);

        private void Capsule(Vector3 position, out Vector3 bottom, out Vector3 top, out float radius)
        {
            Vector3 center = position + transform.TransformVector(controller.center);
            Vector3 axis = Vector3.up * Mathf.Max(0f, controller.height * 0.5f - controller.radius);
            radius = ProbeRadius;
            bottom = center - axis;
            top = center + axis;
        }
    }
}
