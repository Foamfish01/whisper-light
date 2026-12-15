Shader "Hidden/LastLight/MoonStory"
{
    Properties { [PerRendererData] _MainTex ("Paper",2D)="white"{} }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Out vert(float4 pos:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Out o; o.pos=UnityObjectToClipPos(pos); o.uv=uv; o.color=color; return o;
            }
            float4 _Scroll;
            float _Clock;
            float hash(float2 p)
            {
                float3 k=frac(p.xyx*float3(.1031,.11369,.13787));
                k+=dot(k,k.yzx+19.19);
                return frac((k.x+k.y)*k.z);
            }
            float ink(float2 p)
            {
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float ridge(float x,float s)
            {
                return ink(float2(x*3.2,s))*.15+ink(float2(x*7.3,s))*.069+
                       ink(float2(x*21,s))*.025+ink(float2(x*72,s))*.009+ink(float2(x*255,s))*.003;
            }
            float motes(float2 p,float t,float freq,float stretch)
            {
                float2 q=p*freq;
                float2 u=floor(q);
                float n=hash(u);
                float2 d=frac(q)-.5+.28*sin(n*float2(133,389)+t*float2(.38,.9));
                d.y*=stretch;
                float r=dot(d,d);
                return smoothstep(.48,.88,n)*(.58+.4*sin(n*230+t*1.5))*(exp(-r*980)+.16*exp(-r*98));
            }
            float post(float2 p,float2 h)
            {
                float2 q=abs(p)-h;
                return 1-smoothstep(-.001,.001,max(q.x,q.y));
            }
            float3 tower(float3 c,float2 uv,float on)
            {
                float2 p=uv-float2(0,.113);
                float x=abs(p.x);
                float2 leg=float2(x-.033+.082*p.y,p.y+.086);
                float silhouette=max(post(leg,float2(.003,.087)),post(p,float2(.046,.026)));
                float rung=frac(-p.y*18)-.5;
                silhouette=max(silhouette,step(p.y,-.022)*step(-.168,p.y)*step(x,.036-.08*p.y)*
                    (1-smoothstep(.001,.003,abs(abs(rung)*.068-x))));
                silhouette=max(silhouette,post(p+float2(0,.025),float2(.058,.003)));
                silhouette=max(silhouette,step(.023,p.y)*(1-smoothstep(.055,.058,x+1.94*(p.y-.023))));
                silhouette=max(silhouette,post(p-float2(0,.056),float2(.0016,.013)));
                c=lerp(c,float3(.019,.059,.092),silhouette);
                float panes=post(p,float2(.04,.016))*step(.068,abs(frac(p.x*60+.5)-.5));
                float ray=exp(-abs(p.y-.06*p.x*sin(.7*_Clock))*110-abs(p.x)*6);
                return c+on*float3(1,.66,.26)*(panes*1.4+exp(-length(p)*12)*.96+.33*ray);
            }
            half4 frag(Out i):SV_Target
            {
                float2 p=(i.uv-.5)*_Scroll.xy;
                float t=_Clock,k=_Scroll.z,e=_Scroll.w;
                float3 dark=float3(.014,.039,.066);
                float3 gold=float3(1,.68,.31);
                float3 jade=float3(.49,.877,.887);
                float shore=-.051;
                float water=1-smoothstep(shore-.002,shore+.002,p.y);
                float2 q=float2(p.x,abs(p.y-shore)+shore);
                float wave=ink(float2(p.x*26,p.y*285+t*1.3))-.5;
                q.x+=water*wave*.042;
                q.y+=water*(wave*.024+.003*sin(230*p.y-1.8*t));
                // Dusk starts with a chain of lights. Cold mist creeps uphill, from right to left.
                float push=k<.5 ? 0 : k<1.5 ? smoothstep(.08,5.68,e) : 1;
                float appear=k<2.5 ? 0 : k<3.5 ? smoothstep(.0,1.65,e) : 1;
                float nearLetter=k<3.5?0:(k<4.5?smoothstep(.1,2.6,e):1);
                float last=k<4.5?0:smoothstep(.0,2.1,e);
                float light=(.86+.03*sin(t*3.2)+.14*last);
                float clouds=ink(q*float2(3,23)+float2(t*.019,0))*.67+
                             ink(q*float2(12,76)-float2(t*.044,0))*.33;
                float3 c=lerp(float3(.26,.48,.56),dark,smoothstep(.016,.51,q.y));
                c+=jade*(.12+.14*(1-push))*exp(-abs(q.x)*3.8-abs(q.y-.135)*6);
                c+=motes(q,t,18,1.12)*smoothstep(.13,.42,q.y)*.88;
                c+=float3(.31,.54,.55)*(clouds-.48)*.47*exp(-abs(q.y-.224)*6);
                c+=gold*(1-push)*.21*exp(-abs(q.y-.11)*8);
                float gate=smoothstep(.04,.52,abs(q.x));
                float a=ridge(q.x+.004*t,5.34)*(.46+.61*gate)+.064*gate-.017;
                float b=ridge(q.x-.002*t,15.75)*(.38+.76*gate)-.044;
                float h=ridge(q.x,4.47)*(.25+gate*.8)-.085;
                c=lerp(c,float3(.15,.325,.39)+clouds*.085,1-smoothstep(a-.001,a+.001,q.y));
                c+=float3(.56,.739,.75)*exp(-abs(q.y-b-.015)*29)*(.16+.22*clouds);
                c=lerp(c,float3(.081,.211,.272),1-smoothstep(b-.001,b+.001,q.y));
                // Each ridge has a watchtower. Local lights wink out as the mist passes.
                float2 leftTower=(q-float2(-.327,.06))*1.72;
                float2 rightTower=(q-float2(.321,.077))*1.84;
                float lampsLeft=1-smoothstep(.65,.83,push);
                float lampsRight=1-smoothstep(.12,.32,push);
                float beacons=1-.76*appear;
                c=lerp(c,tower(c,leftTower,lampsLeft),beacons);
                c=lerp(c,tower(c,rightTower,lampsRight),beacons);
                float band=1-smoothstep(.05,.32,abs(q.y-.075));
                float bank=smoothstep(.47,.89,push+q.x*.52+.32*(clouds-.4)+.15);
                c=lerp(c,float3(.13,.30,.39)+clouds*float3(.09,.15,.18),band*bank*(.67+.19*appear));
                // A wisp moves above each dark beacon, then recedes behind the lookout.
                float custody=(k<1.5 ? 0 : k<2.5 ? smoothstep(0,1.35,e) : 1-appear);
                if(custody>.001)
                {
                    float2 wisp=float2(abs(q.x)-.323-.014*sin(33*q.x+1.2*t),q.y-.188-.011*sin(27*q.x+2.35*t));
                    float2 flare=wisp*float2(1,.65);
                    float d2=dot(flare,flare);
                    float haze=exp(-d2*457)*(.31+clouds);
                    float ember=exp(-d2*10500)+.6*exp(-d2*1000);
                    c=lerp(c,dark,custody*haze*.93);
                    c+=custody*lerp(float3(1,.44,.13),jade,step(0.,q.x))*ember;
                }
                c=lerp(c,tower(c,q,light),appear);
                c+=jade*exp(-abs(q.y-h-.02)*26)*clouds*.23;
                c=lerp(c,float3(.026,.102,.131),1-smoothstep(h-.001,h+.001,q.y));
                float shine=0;
                float closest=clamp(floor((.49-q.x)*(12/.98)+.5),0,12);
                [unroll] for(int offset=-1;offset<=1;offset++)
                {
                    float j=closest+offset;
                    float s=j/12.0;
                    float2 pos=float2(.49-s*.98,.04+.034*sin(s*9.3)+.015*sin(s*20.8));
                    float2 dd=q-pos;
                    float d2=dot(dd,dd);
                    float spark=step(0.,j)*step(j,12.)*(1-smoothstep(.02+.79*s,.13+.79*s,push));
                    shine+=spark*(1.6*exp(-d2*65000)+.6*exp(-d2*1670)+.23*exp(-d2*270))*(.96+.04*sin(t*4+j));
                }
                c+=gold*shine;
                float2 wisps=q+float2(.012*sin(t*.4+q.y*11),-.008*t);
                c+=gold*motes(wisps,t,10,.79)*exp(-abs(q.y-.058)*16)*(.36+light+.48*(1-push));
                c=lerp(c,c*float3(.44,.64,.74)+.067*wave,water);
                // Narrow bands of amber reflected from the remaining tower on the water.
                float glint=abs(p.x+wave*.036+.008*sin(280*p.y+t));
                c+=water*gold*light*(.16+.29*last)*exp(-glint*14)*smoothstep(-.24,-.075,p.y)*saturate(.55+wave*2.6);
                c+=gold*nearLetter*.21*exp(-length(p-float2(-.49,-.04))*5);
                c=lerp(c,dark,.94*(1-smoothstep(-.202,-.078,p.y)));
                // The last page opens like silk across the water. Keep ink away from the reflection.
                float unfurl=last>0?smoothstep(0,.65,e):0;
                float2 panel=abs(p+float2(0,.235));
                float deckle=(ink(float2(p.x*286,p.y*195))-.5)*.003;
                float strip=max(panel.x-.632*unfurl,panel.y-.106)+deckle;
                float silk=(1-smoothstep(-.003,.001,strip))*unfurl;
                float rule=max(panel.x-.619*unfurl,panel.y-.096);
                c=lerp(c,float3(.055,.127,.139)+clouds*.022,silk*.85);
                c+=gold*silk*.46*(1-smoothstep(.0004,.0018,abs(rule)));
                c+=gold*silk*.29*exp(-abs(strip)*95);
                c+=motes(p+float2(0,-t*.021),t,7,1)*gold*nearLetter*smoothstep(.42,.76,abs(p.x))*.63;
                c=lerp(c,dark,smoothstep(.39,.8,abs(p.y))*.96);
                c*=1-.39*smoothstep(.37,.95,abs(p.x));
                c+=(hash(floor(i.uv*_Scroll.xy*780))-.5)*.022;
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=GammaToLinearSpace(max(c,0));
                #endif
                return half4(c,i.color.a);
            }
            ENDCG
        }
    }
}
