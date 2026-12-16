using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private bool ReadWildlife(float limit,out LightReading reading,out float depth)
        {
            reading=default;depth=limit;
            if(dewNearby)
            {
                var offset=DewCenter-viewMotion.position;
                float z=Vector3.Dot(offset,viewMotion.forward);
                if(z>.48f && z<depth && (offset-z*viewMotion.forward).sqrMagnitude<.36f*.36f)
                {
                    depth=z;
                    reading=new LightReading("林间凝露","提灯靠近 · 每秒补光 4",AtlasKind.Star);
                }
            }
            return reading.Name!=null;
        }
    }
}
