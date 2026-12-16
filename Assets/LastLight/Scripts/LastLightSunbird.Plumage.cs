using UnityEngine;
using System.Collections.Generic;

namespace LastLight
{
    internal sealed partial class LastLightSunbird
    {
        // Restore the sampled rotations before every graph evaluation. Some of the
        // imported CAT joints have no curves and would otherwise accumulate rotation.
        private sealed class Pinion
        {
            public Transform bone;
            public int side, segment;
            public Quaternion sampled;
        }
        private readonly List<Pinion> pinions = new List<Pinion>();
        private float tuck, fan, sweep, bow, cadence=1f, orbit;
        private Vector3 glide;
        private void BindPlumage()
        {
            foreach (var t in shape.GetComponentsInChildren<Transform>(true))
            {
                string n=t.name;
                int side=n.StartsWith("CATRigLArm") ? -1 : n.StartsWith("CATRigRArm") ? 1 : 0;
                int segment=n.Contains("Arm1_") ? 1 : n.Contains("Arm2_") ? 2 : n.Contains("ArmPalm_") ? 3 : 0;
                if (side!=0 && segment==0) continue;
                if (side==0)
                {
                    if (n.StartsWith("CATRigTail1_")) segment=4;
                    else if (n.StartsWith("CATRigTail3_")) segment=5;
                    else if (n.StartsWith("CATRigSpine4_")) segment=6;
                    else continue;
                }
                pinions.Add(new Pinion{ bone=t,side=side,segment=segment,sampled=t.localRotation });
            }
        }

        private void AnimateFlight(float delta,float speed,float fold,float spread,float lean,float nod)
        {
            float k=1-Mathf.Exp(-11f*delta);
            tuck=Mathf.Lerp(tuck,fold,k);
            fan=Mathf.Lerp(fan,spread,k);
            sweep=Mathf.Lerp(sweep,lean,1-Mathf.Exp(-5*delta));
            bow=Mathf.Lerp(bow,nod,k);
            cadence=Mathf.Lerp(cadence,speed,k);
            foreach (var joint in pinions) joint.bone.localRotation=joint.sampled;
            rig.Pose(0,0,delta*cadence);
            Vector3 up=shape.up, forward=shape.forward, right=shape.right;
            foreach (var joint in pinions)
            {
                var t=joint.bone;
                joint.sampled=t.localRotation;
                if (joint.side!=0)
                {
                    float r=joint.segment==1?1f:joint.segment==2?.72f:.38f;
                    float side=Vector3.Dot(t.position-shape.position,right)>0?1:-1;
                    t.rotation=Quaternion.AngleAxis(side*r*(tuck*24-fan*7),up)*
                        Quaternion.AngleAxis(side*r*(fan*15-tuck*10)+sweep*1.2f,forward)*t.rotation;
                }
                else if (joint.segment==6)
                    t.rotation=Quaternion.AngleAxis(bow,right)*t.rotation;
                else
                {
                    float lag=joint.segment==4?0:.72f;
                    t.rotation=Quaternion.AngleAxis(sweep*7+Mathf.Sin(elapsed*3.7f-lag)*3,up)*
                        Quaternion.AngleAxis(fan*8+Mathf.Sin(elapsed*5-lag)*4-tuck*5,right)*t.rotation;
                }
            }
        }
    }
}
