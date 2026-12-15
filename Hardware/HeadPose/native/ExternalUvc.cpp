// Capture only the external UVC interface. Select a native transport mode before
// requesting a single sample. This DLL is loaded by the isolated camera process.
#define NOMINMAX
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <mferror.h>
#include <wrl/client.h>
#include <cmath>
#include <cstring>
using Microsoft::WRL::ComPtr;
#define REQUIRE(expr) do { const HRESULT stepResult = (expr); if (FAILED(stepResult)) return stepResult; } while(0)
#define API extern "C" __declspec(dllexport)
struct Format { UINT32 w, h, num, den, code; };
struct Devices {
    IMFActivate** list = nullptr;
    UINT32 n = 0;
    ~Devices() { for (UINT32 i=0;i<n;++i) list[i]->Release(); CoTaskMemFree(list); }
};
struct Session {
    ComPtr<IMFMediaSource> source;
    ComPtr<IMFSourceReader> reader;
    bool mf = false;
    ~Session() {
        // The Media Foundation reader owns Shutdown after successful creation.
        // Do not shut the same UVC source down a second time.
        if(reader) {
            reader->Flush(static_cast<DWORD>(MF_SOURCE_READER_ALL_STREAMS));
            reader.Reset();
        } else if(source) {
            source->Shutdown();
        }
        source.Reset();
        if(mf) MFShutdown();
    }
};
static constexpr DWORD video = static_cast<DWORD>(MF_SOURCE_READER_FIRST_VIDEO_STREAM);
static constexpr DWORD mjpg = 0x47504a4d, yuy2 = 0x32595559, nv12 = 0x3231564e;
static bool exactDevice(const wchar_t* path) {
    const wchar_t* prefix = LR"(\\?\usb#vid_349c&pid_3307&mi_00#)";
    return path && _wcsnicmp(path,prefix,wcslen(prefix)) == 0;
}
static double score(Format m) {
    if (!m.den || m.w < 320 || m.h < 180 || m.w>640 || m.h>480 || (m.w%2) || (m.h%2)) return 1e9;
    const double rate=double(m.num)/m.den;
    if(rate<9 || rate>31) return 1e9;
    if (m.code==mjpg) return 100*std::abs(rate-15)+std::abs(int(m.w)-640)*.4+std::abs(int(m.h)-480)*.2;
    if (m.code!=nv12 && m.code!=yuy2) return 1e9;
    const double bytes=m.w*m.h*rate*(m.code==nv12?1.5:2.);
    // Favour small uncompressed modes. Never fall back to 640x480 raw at 30 Hz.
    if (bytes > 10000000) return 1e9;
    return 2500+bytes/4000+std::abs(rate-15)*30;
}
static HRESULT describe(IMFMediaType* t,Format& m) {
    GUID subtype;
    REQUIRE(t->GetGUID(MF_MT_SUBTYPE,&subtype));
    if(subtype!=MFVideoFormat_MJPG && subtype!=MFVideoFormat_YUY2 && subtype!=MFVideoFormat_NV12) return MF_E_INVALIDMEDIATYPE;
    m.code=subtype.Data1;
    REQUIRE(MFGetAttributeSize(t,MF_MT_FRAME_SIZE,&m.w,&m.h));
    return MFGetAttributeRatio(t,MF_MT_FRAME_RATE,&m.num,&m.den);
}
static HRESULT openCamera(Session& s,Format& fmt,DWORD& stage) {
    stage=1;
    REQUIRE(MFStartup(MF_VERSION));
    s.mf=true;
    Devices d;
    ComPtr<IMFAttributes> attr;
    REQUIRE(MFCreateAttributes(&attr,2));
    REQUIRE(attr->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE,MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID));
    REQUIRE(MFEnumDeviceSources(attr.Get(),&d.list,&d.n));
    IMFActivate* target=nullptr;
    for(UINT32 i=0;i<d.n;++i) {
        LPWSTR path=nullptr;
        UINT32 len=0;
        if(FAILED(d.list[i]->GetAllocatedString(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK,&path,&len))) continue;
        bool matched=exactDevice(path);
        CoTaskMemFree(path);
        if(matched) {
            if(target) return HRESULT_FROM_WIN32(ERROR_DUP_NAME);
            target=d.list[i];
        }
    }
    if(!target) return HRESULT_FROM_WIN32(ERROR_NOT_FOUND);
    stage=2;
    REQUIRE(target->ActivateObject(IID_PPV_ARGS(&s.source)));
    ComPtr<IMFAttributes> options;
    REQUIRE(MFCreateAttributes(&options,1));
    REQUIRE(options->SetUINT32(MF_READWRITE_DISABLE_CONVERTERS,TRUE));
    REQUIRE(MFCreateSourceReaderFromMediaSource(s.source.Get(),options.Get(),&s.reader));
    stage=3;
    ComPtr<IMFMediaType> best;
    double lowest=1e9;
    for (DWORD i=0;i<512;++i) {
        ComPtr<IMFMediaType> t;
        HRESULT hr=s.reader->GetNativeMediaType(video,i,&t);
        if(hr==MF_E_NO_MORE_TYPES) break;
        REQUIRE(hr);
        Format m{};
        if(FAILED(describe(t.Get(),m))) continue;
        double rank=score(m);
        if(rank<lowest) { lowest=rank; best=t; }
    }
    if(!best) return MF_E_INVALIDMEDIATYPE;
    stage=4;
    REQUIRE(s.reader->SetCurrentMediaType(video,nullptr,best.Get()));
    ComPtr<IMFMediaType> actual;
    REQUIRE(s.reader->GetCurrentMediaType(video,&actual));
    REQUIRE(describe(actual.Get(),fmt));
    if(score(fmt)>=1e9) return MF_E_INVALIDMEDIATYPE;
    stage=5;
    return S_OK;
}
API HRESULT OpenExternal(Session** session,Format* fmt,DWORD* stage) {
    if(!session||!fmt||!stage) return E_POINTER;
    *session=new(std::nothrow) Session;
    return *session?openCamera(**session,*fmt,*stage):E_OUTOFMEMORY;
}
API HRESULT NextFrame(Session* s, BYTE* dst,DWORD capacity,DWORD* used) {
    if(!s||!s->reader||!dst||!used) return E_POINTER;
    *used=0;
    DWORD flags=0;
    ComPtr<IMFSample> sample;
    REQUIRE(s->reader->ReadSample(video,0,nullptr,&flags,nullptr,&sample));
    if(flags&(MF_SOURCE_READERF_ERROR|MF_SOURCE_READERF_ENDOFSTREAM|MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED|MF_SOURCE_READERF_NATIVEMEDIATYPECHANGED)) return E_UNEXPECTED;
    if(!sample) return S_FALSE;
    ComPtr<IMFMediaBuffer> buf;
    REQUIRE(sample->ConvertToContiguousBuffer(&buf));
    BYTE* data=nullptr;
    DWORD count=0;
    REQUIRE(buf->Lock(&data,nullptr,&count));
    if(count && count<=capacity) {memcpy(dst,data,count);*used=count;}
    REQUIRE(buf->Unlock());
    return *used?S_OK:HRESULT_FROM_WIN32(ERROR_BAD_LENGTH);
}
API void CloseExternal(Session* s) { delete s; }
API int OfflineCheck() {
    return exactDevice(LR"(\\?\USB#VID_349C&PID_3307&MI_00#id)") &&
        !exactDevice(LR"(\\?\USB#VID_349C&PID_3307&MI_02#id)") &&
        !exactDevice(LR"(\\?\ROOT#usb#vid_349c&pid_3307&mi_00#x)") &&
        score({640,480,15,1,mjpg})<score({640,480,30,1,mjpg}) &&
        score({640,480,30,1,mjpg})<score({320,240,15,1,yuy2}) &&
        score({640,480,30,1,yuy2})>=1e9;
}
