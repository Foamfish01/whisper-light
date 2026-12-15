using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private LastLightAngler shoreAngler;
        internal Vector4 AnglerMist { get; private set; }
        internal float AnglerMistStrength => shoreAngler ? shoreAngler.MistStrength : 0f;
        internal Vector4 AnglerLure => shoreAngler ? shoreAngler.LureLight : Vector4.zero;

        private void InstallShoreAngler()
        {
            if (!pierDeck || !Terrain.activeTerrain) return;
            var prefab = Resources.Load<GameObject>(LastLightAngler.Asset + "model");
            if (!prefab) return;
            var terrain = Terrain.activeTerrain;
            var position = ForestGround(terrain, new Vector3(1257.7f, 0f, 1648.9f));
            position.y += 1.22f;
            var creature = new GameObject("浅湾诱灯鱼");
            creature.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.forward));
            var fish = creature.AddComponent<LastLightAngler>();
            if (!fish.Initialize(this, terrain, prefab, 1650.85f))
            {
                Destroy(creature);
                return;
            }
            shoreAngler = fish;
            AnglerMist = new Vector4(position.x, position.y, position.z, 7.5f);
        }
    }
}
