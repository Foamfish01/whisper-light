using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        internal const int StorageSize = 12;
        private const string StorageAsset = "LastLightBase/StorageCrate/";
        private Material crateMaterial;
        private LastLightInventory towerStorage;
        private Transform towerBedMarker;
        private bool restedAfterTowers;
        private bool BothTowersLit => forestTowerBeacon && forestTowerBeacon.completed && lakeBeacon && lakeBeacon.completed;
        private float nextDamageAt;

        private void InstallTowerBase()
        {
            if (!respawnPoint || respawnPoint.name != "Bedside respawn") return;
            Transform tower = respawnPoint.parent;
            if (!tower) return;

            Transform bed = towerBedMarker = tower.Find("SM_SingleBed_11");
            if (bed && !bed.TryGetComponent<LastLightObject>(out _))
            {
                var rest = bed.gameObject.AddComponent<LastLightObject>();
                rest.kind = ObjectKind.Bed;
                rest.label = "床";
            }

            Transform packingBox = tower.Find("SM_CardboardBox_A4 (1)");
            if (!packingBox) return;
            // Keep the crate visible from the bed and clear of the desk legs.
            GameObject crate = PlaceCrate(tower, "塔屋储物箱", new Vector3(4.51f, -0.05f, 0.48f));
            if (!crate) return;
            crate.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var storage = crate.AddComponent<LastLightObject>();
            storage.kind = ObjectKind.Storage;
            storage.label = "塔屋储物箱";
            towerStorage = new LastLightInventory(StorageSize);
            storage.SetStorage(towerStorage);
            packingBox.gameObject.SetActive(false);
        }

        private GameObject PlaceCrate(Transform parent, string objectName, Vector3 position)
            => PlaceProp(parent, objectName, position, StorageAsset, new Vector2(.70f, .54f), ref crateMaterial, singleCrate: true);

        private static GameObject PlaceProp(Transform parent, string objectName, Vector3 position, string asset,
            Vector2 dimensions, ref Material material, bool singleCrate = false)
        {
            var prefab = Resources.Load<GameObject>(asset + "model");
            if (!prefab) return null;
            var crate = new GameObject(objectName);
            crate.transform.SetParent(parent, false);
            crate.transform.localPosition = position;

            GameObject visual = Instantiate(prefab, crate.transform);
            if (singleCrate) LastLightChest.PrepareCrate(visual.transform);
            Renderer[] meshes = visual.GetComponentsInChildren<Renderer>();
            if (meshes.Length == 0)
            {
                Destroy(crate);
                return null;
            }

            Bounds bounds = PropBounds(meshes);
            float scale = Mathf.Min(dimensions.x / Mathf.Max(.01f, Mathf.Max(bounds.size.x, bounds.size.z)),
                dimensions.y / Mathf.Max(.01f, bounds.size.y));
            visual.transform.localScale *= scale;
            bounds = PropBounds(meshes);
            visual.transform.position += crate.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            var standard = Shader.Find("Standard");
            if (!material && standard)
            {
                material = new Material(standard);
                material.mainTexture = Resources.Load<Texture2D>(asset + "albedo");
                material.SetTexture("_BumpMap", Resources.Load<Texture2D>(asset + "normal"));
                material.SetTexture("_OcclusionMap", Resources.Load<Texture2D>(asset + "occlusion"));
                var metallic = Resources.Load<Texture2D>(asset + "metal-smooth");
                if (metallic)
                {
                    material.SetTexture("_MetallicGlossMap", metallic);
                    material.EnableKeyword("_METALLICGLOSSMAP");
                }
                else material.SetFloat("_Glossiness", .16f);
                material.EnableKeyword("_NORMALMAP");
            }
            if (material)
            {
                foreach (Renderer mesh in meshes)
                {
                    var materials = mesh.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = material;
                    mesh.sharedMaterials = materials;
                }
            }

            bounds = PropBounds(meshes);
            var collider = crate.AddComponent<BoxCollider>();
            collider.center = crate.transform.InverseTransformPoint(bounds.center);
            collider.size = bounds.size;
            return crate;
        }

        private static Bounds PropBounds(Renderer[] meshes)
        {
            Bounds bounds = meshes[0].bounds;
            for (int i = 1; i < meshes.Length; i++) bounds.Encapsulate(meshes[i].bounds);
            return bounds;
        }

        internal void OpenStorage(LastLightInventory storage, LastLightChest chest) => ui.OpenStorage(storage, chest);

        internal void UseTowerBed()
        {
            boundLight = null;
            ResetWindowEvening();
            RestAtBed();
            if (BothTowersLit && !restedAfterTowers)
            {
                restedAfterTowers=true;
                TrackMainJourney();
                if(FinaleReady)SummonSunbird();
            }
            RefreshGathering();
            SaveProgress(true);
        }

        private void RefreshGathering()
        {
            foreach (var node in progressNodes)
                if (node.kind == ObjectKind.HarvestWood || node.kind == ObjectKind.HarvestStone) node.RestoreGathering(0);
        }

        internal void RestAtBed()
        {
            Health = MaxHealth;
            RefillLightEnergy();
            sprintSeconds = SprintDuration;
        }

        public bool TakeDamage(float amount)
        {
            if (DebugMode || paused || !(amount > 0f) || Time.time < nextDamageAt) return false;
            if (AbsorbWithLightShield()) return false;
            ApplyDamage(amount);
            return true;
        }

        private void ApplyDamage(float amount)
        {
            if (DebugMode || SeeingDawn) return;
            ReportPlayerHurt(amount);
            Health -= amount;
            if (Health <= 0f) BeginPassage(true);
            else nextDamageAt = Mathf.Max(nextDamageAt, Time.time + 0.65f);
        }

        private void Respawn()
        {
            ResetFlight();
            controller.enabled = false;
            if (returningToLight) LandAtNearestLight();
            else if (boundLight && FindLightLanding(boundLight,out var spawn,out var look))
                transform.SetPositionAndRotation(spawn,look);
            else
            {
                boundLight=null;
                transform.position = respawnPoint ? respawnPoint.position : initialPosition;
                if (respawnPoint) transform.rotation = respawnPoint.rotation;
            }
            landingWeight=stepAmplitude=0f;
            plunging=plungeLanded=false;
            nextVisibility = nextPatrolCheck = nextEcologyRefresh = 0;
            verticalSpeed = 0f;
            trackingFall = false;
            climbing = jumpCanClimb = false;
            UpdateCrouch(false, 1f);
            controller.enabled = true;
            RestAtBed();
            nextDamageAt = Time.time + 1.25f;
            if (forestGuard) forestGuard.ResetFight();
            if (forestBoss) forestBoss.ResetFight();
            if (lakeGuard) lakeGuard.ResetFight();
            if (shoreAngler) shoreAngler.ResetFight();
            ResetPatrols();
            CancelChimes();
            SilenceBellCamp();
            shieldUntil = 0f;
            ResetLanternCombat();
        }
    }
}
