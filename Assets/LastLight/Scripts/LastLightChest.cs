using UnityEngine;

namespace LastLight
{
    // The three supplied FBXs use a local X hinge at the back and face +Z.
    [DisallowMultipleComponent]
    internal sealed class LastLightChest : MonoBehaviour
    {
        private Transform lid, clasp, loop;
        private Quaternion closed, latched, fastened;
        private bool opening, pendant;
        private float progress;
        private Light spill;
        private bool bedside;
        private const float OpenSeconds = .56f;
        private const float CloseSeconds = .38f;
        internal const float PanelDelay = .44f;

        // The crate FBX is a catalogue pair, A shut and B already open. Keep both
        // on scenery stands but fit the interactive collider to the closed A alone.
        internal static void PrepareCrate(Transform model)
        {
            if (!model.Find("old_military_crate_lid_a")) return;
            foreach (Transform part in model)
                if (part.name.StartsWith("old_military_crate_", System.StringComparison.Ordinal) &&
                    part.name.EndsWith("_b", System.StringComparison.Ordinal))
                    part.gameObject.SetActive(false);
        }

        internal static void Attach(LastLightObject owner)
        {
            Transform root = owner.transform;
            if (root.childCount == 0) return;
            Transform model = root.GetChild(0);
            Transform hinge = model.Find("old_military_crate_lid_a");
            if (!hinge) hinge = model.Find("treasure_chest_lid");
            if (!hinge) hinge = model.Find("metal_toolbox_lid");
            if (!hinge) return; // A roaming parcel is a basket, with no hinge.

            var motion = owner.gameObject.AddComponent<LastLightChest>();
            motion.lid = hinge;
            var body = model.Find("metal_toolbox");
            motion.closed = body ? body.localRotation : hinge.localRotation;
            motion.clasp = model.Find("treasure_chest_lock");
            motion.pendant = motion.clasp != null;
            if (motion.pendant) motion.clasp.SetParent(hinge, true);
            else motion.clasp = model.Find("old_military_crate_latch_a");
            motion.loop = model.Find("old_military_crate_loop_a");
            if (motion.clasp) motion.latched = motion.clasp.localRotation;
            if (motion.loop) motion.fastened = motion.loop.localRotation;
            motion.bedside = owner.kind == ObjectKind.Storage;
            if (motion.bedside) motion.CreateSpill();
            motion.Restore(owner.completed);
        }

        internal void Restore(bool opened)
        {
            opening = opened;
            progress = opened ? 1f : 0f;
            Pose();
            enabled = false;
        }

        internal void Move(bool open)
        {
            if (opening == open) return;
            opening = open;
            if (open && !spill) CreateSpill();
            enabled = true;
        }

        private void Update()
        {
            float previous = progress;
            progress = Mathf.MoveTowards(progress, opening ? 1f : 0f,
                Time.unscaledDeltaTime / (opening ? OpenSeconds : CloseSeconds));
            Pose();
            if (previous < .36f && progress >= .36f) ReleaseMotes();
            if (progress == (opening ? 1f : 0f)) enabled = false;
        }

        private void CreateSpill()
        {
            // The tower's lightmap contains no contribution for runtime props.
            // Only the storage chest keeps its bedside fill after the hinge settles.
            var holder = new GameObject("Chest bounce");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = bedside ? new Vector3(.24f, 1.12f, .36f) :
                new Vector3(0, transform.InverseTransformPoint(lid.position).y + .19f, .04f);
            spill = holder.AddComponent<Light>();
            spill.type = LightType.Point;
            spill.shadows = LightShadows.None;
            spill.range = bedside ? 2.36f : 1.46f;
            spill.color = bedside ? new Color(1f,.81f,.61f) : new Color(1f,.69f,.31f);
            spill.intensity = 0;
        }

        private void Pose()
        {
            float free = Mathf.SmoothStep(0, 1, progress / .20f);
            float swing = Mathf.InverseLerp(.14f, .86f, progress);
            float settle = Mathf.SmoothStep(0, 1, (progress - .86f) / .14f);
            float angle = 103f * Mathf.SmoothStep(0, 1, swing) - 4f * settle;
            lid.localRotation = Quaternion.AngleAxis(-angle, Vector3.right) * closed;
            if (clasp)
            {
                float turn = pendant ? .9f * angle - 31f * free : -39f * free + 24f * swing;
                clasp.localRotation = Quaternion.AngleAxis(turn, Vector3.right) * latched;
            }
            if (loop) loop.localRotation = Quaternion.AngleAxis(151f * free, Vector3.right) * fastened;
            if (spill)
            {
                float pulse = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.17f, 1f, progress));
                spill.intensity = (bedside ? 1.12f : 0f) + (opening ? pulse * pulse * .86f : 0f);
                if (!bedside && (progress == 0f || progress == 1f))
                {
                    Destroy(spill.gameObject);
                    spill = null;
                }
            }
        }

        private void ReleaseMotes()
        {
            var flecks = LastLightWorldParticles.Create(null, "箱中余辉");
            if (!flecks) return;
            var main = flecks.main;
            main.useUnscaledTime = true;
            main.gravityModifier = .025f;
            main.duration = .1f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var bounds = GetComponent<BoxCollider>();
            Vector3 center = bounds ? transform.TransformPoint(bounds.center) : transform.position;
            center.y = lid.position.y + .035f;
            flecks.transform.position = center;
            flecks.Play();
            for (int i = 0; i < 14; i++)
            {
                float phase = i * 2.39996f;
                Vector3 offset = new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase));
                flecks.Emit(new ParticleSystem.EmitParams {
                    position = center + offset * (.06f + .026f * (i % 4)),
                    velocity = offset * .14f + Vector3.up * (.28f + .063f * (i % 6)),
                    startSize = .014f + .004f * (i % 4), startLifetime = .39f + .07f * (i % 5),
                    startColor = new Color(1f, .77f + .04f * (i % 5), .39f, .92f)
                }, 1);
            }
        }
    }
}
