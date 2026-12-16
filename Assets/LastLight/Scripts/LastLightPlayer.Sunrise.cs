using UnityEngine;
using PostProcessing = UnityEngine.Rendering.PostProcessing;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        internal bool Daybreak { get; private set; }
        private LastLightSunbird sunbird;
        internal bool Dueling=>sunbird && sunbird.Fighting;
        internal LastLightSunbird Phoenix=>sunbird;
        private bool DisturbedBySun=>Dueling || SeeingDawn;
        internal float DawnAge=>Daybreak ? Time.time-dawnStart : -1f;
        internal bool SeeingDawn=>Daybreak && DawnAge<14f;
        internal Vector3 DawnOrigin=>sunbird?sunbird.Nest:ClearAreaCenter;
        internal float ClearSky {get;private set;}
        private float dawnStart=-100f;
        private Light daylight;
        private Color oldSun,oldSky,oldEquator,oldGround,oldFog;
        private Quaternion oldAngle;
        private float oldPower,oldReflection;
        private AudioSource dawnSong;
        // Above the valley's global grade (1), below the tower interior (2).
        // One transient override shared by both eyes. Never edit the imported profiles.
        private PostProcessing.PostProcessVolume sunGrade;
        private void PrepareSunGrade()
        {
            if(!view || !view.TryGetComponent<PostProcessing.PostProcessLayer>(out var layer)
                || layer.volumeLayer.value==0)return;
            int index=0;
            while((layer.volumeLayer.value & (1<<index))==0)index++;
            var color=ScriptableObject.CreateInstance<PostProcessing.ColorGrading>();
            color.enabled.Override(true);
            color.postExposure.Override(.29f);
            color.temperature.Override(1f);
            color.tint.Override(0f);
            color.saturation.Override(2f);
            color.contrast.Override(15f);
            sunGrade=PostProcessing.PostProcessManager.instance.QuickVolume(index,1.5f,color);
            sunGrade.name="Valley daylight";
            sunGrade.weight=0;
        }
        private bool litSky;
        private static float DawnCurve(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        private bool FinaleReady=>BothTowersLit && restedAfterTowers && PaidCommissions==jobPaid.Length;
        private void SummonSunbird()
        {
            if(sunbird || !patrolTerrain || Daybreak || !FinaleReady)return;
            Vector3 site=ForestGround(patrolTerrain,ClearAreaCenter+new Vector3(-16,0,11));
            sunbird=new GameObject(LastLightSunbird.Title).AddComponent<LastLightSunbird>();
            sunbird.Begin(this,site,patrolTerrain);
            foreach(var unit in driftPool)
                if(unit && unit.Alive && HabitatDistance(unit.Home,site)<24f)unit.Sleep();
            LastLightSfx.PlayAt("glade_wings",site+Vector3.up*8,.81f);
        }
        internal void WelcomeSun()
        {
            if(Daybreak || !FinaleReady)return;
            Daybreak=true;
            dawnStart=Time.time;
            // The outcome is permanent even if the player closes the scene during the sky transition.
            RequestProgressSave();
            SaveProgress();
            nextDamageAt=Mathf.Max(nextDamageAt,Time.time+14f);
            RestoreDay();
            LastLightSfx.Play("tower_bell",.82f);
            LastLightSfx.PlayAfter("prism_full",1.25f,.68f);
            LastLightSfx.PlayAfter("glade_wings",3.2f,.76f);
            LastLightSfx.PlayAfter("glade_warbler",9.4f,.61f);
            dawnSong=gameObject.AddComponent<AudioSource>();
            dawnSong.playOnAwake=false;dawnSong.volume=0;
            dawnSong.clip=Resources.Load<AudioClip>("MoonScore/MoonHome");
            dawnSong.Play();
        }
        private void RestoreDay()
        {
            if(!litSky){
                oldSky=RenderSettings.ambientSkyColor;oldEquator=RenderSettings.ambientEquatorColor;
                oldGround=RenderSettings.ambientGroundColor;oldReflection=RenderSettings.reflectionIntensity;
                oldFog=RenderSettings.fogColor;
                foreach(var l in FindObjectsOfType<Light>())
                    if(l.type==LightType.Directional && l.enabled){daylight=l;break;}
                if(daylight){
                    oldSun=daylight.color;oldPower=daylight.intensity;
                    oldAngle=daylight.transform.rotation;
                }
                PrepareSunGrade();
                litSky=true;
            }
            foreach(var unit in driftPool)if(unit)unit.Sleep();
            ApplySun(DawnAge);
        }
        private void TickSun(float dt)
        {
            if(sunbird && !Daybreak){
                bool close=(transform.position-sunbird.Nest).sqrMagnitude<100*100;
                if(sunbird.gameObject.activeSelf!=close)sunbird.gameObject.SetActive(close);
                if(!close && Dueling)sunbird.ResetDuel();
            }
            if(sunbird && sunbird.gameObject.activeSelf && !paused)sunbird.Fly(dt);
            if(!Daybreak)return;
            float t=DawnAge;
            if(t<=14f || ClearSky<1f)ApplySun(t);
            if(dawnSong){
                if(t>=14f){Destroy(dawnSong);dawnSong=null;}
                else{
                    if(paused && dawnSong.isPlaying)dawnSong.Pause();
                    else if(!paused && !dawnSong.isPlaying)dawnSong.UnPause();
                    dawnSong.volume=ui.Options.Music*.54f*DawnCurve(0,2,t)*(1-DawnCurve(10,14,t));
                }
            }
        }
        private void ApplySun(float t)
        {
            ClearSky=DawnCurve(1.3f,10.4f,t);
            float day=DawnCurve(4.5f,11.7f,t);
            if(sunGrade)sunGrade.weight=day;
            float gold=DawnCurve(2.2f,6.4f,t)*(1-DawnCurve(6.6f,11.6f,t));
            float turn=DawnCurve(0,9.7f,t);
            Shader.SetGlobalVector("_ValleyDawn",new Vector4(day,gold,turn*2.1f,Mathf.Min(14,t)));
            var angle=Quaternion.Slerp(oldAngle,Quaternion.Euler(47.94f,-38,oldAngle.eulerAngles.z),DawnCurve(2,11,t));
            if(daylight){
                daylight.transform.rotation=angle;
                daylight.color=Color.Lerp(Color.Lerp(oldSun,new Color(1,.57f,.28f),gold),new Color(1,.974f,.919f),day);
                daylight.intensity=Mathf.Lerp(oldPower,1.07f,day)+.48f*gold;
                Shader.SetGlobalVector("_ValleySun",-daylight.transform.forward);
            }
            RenderSettings.ambientSkyColor=Color.Lerp(oldSky,new Color(.395f,.595f,.85f),day)+new Color(.26f,.13f,.045f,0)*gold;
            RenderSettings.ambientEquatorColor=Color.Lerp(oldEquator,new Color(.31f,.40f,.53f),day)+new Color(.2f,.095f,.035f,0)*gold;
            RenderSettings.ambientGroundColor=Color.Lerp(oldGround,new Color(.18f,.188f,.164f),day);
            RenderSettings.fogColor=Color.Lerp(oldFog,new Color(.43f,.665f,.86f),day);
            RenderSettings.reflectionIntensity=Mathf.Lerp(oldReflection,.56f,day);
        }
        private void ReleaseSun()
        {
            if(sunbird)Destroy(sunbird.gameObject);
            if(!litSky)return;
            if(sunGrade)PostProcessing.RuntimeUtilities.DestroyVolume(sunGrade,true,true);
            Shader.SetGlobalVector("_ValleyDawn",Vector4.zero);
            Shader.SetGlobalVector("_ValleySun",Vector4.zero);
            if(daylight){daylight.color=oldSun;daylight.intensity=oldPower;daylight.transform.rotation=oldAngle;}
            RenderSettings.ambientSkyColor=oldSky;RenderSettings.ambientEquatorColor=oldEquator;
            RenderSettings.ambientGroundColor=oldGround;RenderSettings.fogColor=oldFog;
            RenderSettings.reflectionIntensity=oldReflection;
        }
    }
}
