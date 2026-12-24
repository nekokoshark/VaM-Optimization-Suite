#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <atomic>
#include <iostream>
#include <cassert>
#include "fg68.h"
#define LOG_INFO std::cout
#define LOG_ERROR std::cerr
namespace native_capture { static bool enabled(){return true;} }
namespace bridgevrs { static void observe(vr::EVREye,const vr::Texture_t*,const vr::VRTextureBounds_t*){} static void close(){} }
namespace vrperfkit { HMODULE g_moduleSelf=nullptr; static vr::IVRSystem* GetOpenVrSystem(){return nullptr;} }
#include ROUTE_FILE
static unsigned forwarded[2]{},destroyed=0;
static fg68::Detail fault{fg68::Fault::Resize,0,10016,4628};
static fg68::Error send(fg68::C*,vr::EVREye eye,const vr::Texture_t*,const vr::VRTextureBounds_t*,vr::EVRSubmitFlags){++forwarded[eye];return vr::VRCompositorError_None;}
static fg68::Error wait(fg68::C*,fg68::Pose*,uint32_t,fg68::Pose*,uint32_t){return vr::VRCompositorError_None;}
static void post(fg68::C*){}
static bool eye(void*,vr::EVREye,const vr::Texture_t*,const vr::VRTextureBounds_t*,vr::EVRSubmitFlags){return false;}
static void destroy(void*){++destroyed;}
static fg68::Detail detail(void*){return fault;}
static const fg68::Api fake{nullptr,nullptr,eye,destroy,detail};
static void arm(fg68::Port p){route68::resetPairing();route68::session=reinterpret_cast<void*>(1);route68::api=&fake;route68::active=true;route68::target=p.self;route68::owner=GetCurrentThreadId();route68::w=2504;route68::h=1157;route68::retryAt=0;route68::discard=false;}
int main(){fg68::Port p{reinterpret_cast<fg68::C*>(1),wait,send,post};
 arm(p);route68::submit(p,vr::Eye_Left,nullptr,nullptr,vr::Submit_Default);route68::submit(p,vr::Eye_Right,nullptr,nullptr,vr::Submit_Default);
 if(destroyed!=1||forwarded[0]!=1||forwarded[1]!=1||route68::discard||route68::retryAt<=GetTickCount64()){std::cerr<<" FAIL left resize must forward full original pair and cool down\n";return 1;}
 arm(p);forwarded[0]=forwarded[1]=0;route68::submit(p,vr::Eye_Right,nullptr,nullptr,vr::Submit_Default);
 if(destroyed!=2||forwarded[0]||forwarded[1]||!route68::discard){std::cerr<<" FAIL right resize cannot forward partial stereo pair\n";return 2;}
 route68::wait(p.self,wait,nullptr,0,nullptr,0);route68::submit(p,vr::Eye_Left,nullptr,nullptr,vr::Submit_Default);route68::submit(p,vr::Eye_Right,nullptr,nullptr,vr::Submit_Default);
 if(forwarded[0]!=1||forwarded[1]!=1){std::cerr<<" FAIL next complete pair must resume\n";return 3;}
 std::cout<<"\nPASS left resize full original stereo, right resize no partial submit, next frame recovers\n";return 0;}