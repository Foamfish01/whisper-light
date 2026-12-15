using System;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private float strideRemaining = .32f, measuredStride = 1.29f, landingWeight, landingAge;
        private bool leadFoot;
        private TerrainData footTerrain;
        private string[] terrainFootKeys;

        private void AdvanceFootsteps(float distance, bool grounded, bool sprint)
        {
            if (!grounded)
            {
                strideRemaining = Mathf.Min(strideRemaining, .38f);
                return;
            }
            if (distance <= 0f) return;
            strideRemaining -= distance;
            if (strideRemaining > 0f) return;
            measuredStride = crouched ? .96f : sprint ? 1.48f : 1.29f;
            strideRemaining += measuredStride;
            leadFoot = !leadFoot;
            PlayFootfall(crouched ? .32f : sprint ? .72f : .52f);
        }

        private void PlayFootfall(float volume)
        {
            Vector3 foot = FootPosition();
            if (Physics.Raycast(foot + Vector3.up * .20f, Vector3.down, out RaycastHit hit, .70f,
                ~0, QueryTriggerInteraction.Ignore))
                LastLightSfx.Play(FootstepKey(hit), volume, .035f);
        }

        private string FootstepKey(RaycastHit hit)
        {
            if (hit.collider is TerrainCollider ground) return TerrainFootstep(ground, hit.point);
            if (pierDeck && hit.transform.IsChildOf(pierDeck.transform)) return "step_wood";

            for (Transform part = hit.transform; part; part = part.parent)
            {
                string label = part.name;
                if (Contains(label, "stone") || Contains(label, "rock") || Contains(label, "concrete") ||
                    Contains(label, "fort") || Contains(label, "石") || Contains(label, "岩"))
                    return "step_stone";
                if (Contains(label, "stair") || Contains(label, "楼梯")) return "step_wood_stairs";
                if (Contains(label, "LookoutTower") || Contains(label, "瞭望塔"))
                {
                    float heightBelowCabin = ClearAreaCenter.y - hit.point.y;
                    return heightBelowCabin > .85f ? "step_wood_stairs" : "step_wood";
                }
                if (Contains(label, "wood") || Contains(label, "plank") || Contains(label, "deck") ||
                    Contains(label, "floor") || Contains(label, "bridge") || Contains(label, "木"))
                    return "step_wood";
            }
            return "step_grass";
        }

        private string TerrainFootstep(TerrainCollider collider, Vector3 point)
        {
            TerrainData data = collider.terrainData;
            if (!data || data.alphamapLayers == 0) return "step_grass";
            if (data != footTerrain)
            {
                footTerrain = data;
                var layers = data.terrainLayers;
                terrainFootKeys = new string[layers.Length];
                for (int i = 0; i < layers.Length; i++)
                {
                    string name = layers[i] ? layers[i].name : "";
                    terrainFootKeys[i] = Contains(name, "rock") || Contains(name, "cliff") || Contains(name, "stone")
                        ? "step_stone" : Contains(name, "path") || Contains(name, "dirt") ||
                        Contains(name, "mud") || Contains(name, "gravel") ? "step_gravel" : "step_grass";
                }
            }

            Vector3 localPoint = point - collider.transform.position;
            int x = Mathf.Clamp(Mathf.FloorToInt(localPoint.x * data.alphamapWidth / data.size.x), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(localPoint.z * data.alphamapHeight / data.size.z), 0, data.alphamapHeight - 1);
            float[,,] weights = data.GetAlphamaps(x, z, 1, 1);
            int best = 0;
            for (int i = 1; i < data.alphamapLayers; i++)
                if (weights[0, 0, i] > weights[0, 0, best]) best = i;
            return terrainFootKeys[best];
        }

        private static bool Contains(string label, string token) =>
            label.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
