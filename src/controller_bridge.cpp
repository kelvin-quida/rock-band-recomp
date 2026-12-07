#define BEATLES_INPUT_EXPORTS
#include "controller_bridge.h"
#include <SDL3/SDL.h>
#include <algorithm>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

namespace {
struct Device {SDL_JoystickID instance;SDL_Joystick* joystick;SDL_Gamepad* gamepad;BR_Device info{};BR_State state{};};
struct Bridge {
 std::mutex mutex;std::vector<Device> devices;int ready=0;
 Bridge(){std::thread([this]{Run();}).detach();}
 void Run(){
  SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS,"1");
  if(!SDL_InitSubSystem(SDL_INIT_JOYSTICK|SDL_INIT_GAMEPAD)){std::lock_guard lock(mutex);ready=-1;return;}
  auto scan=std::chrono::steady_clock::time_point{};
  for(;;){
   SDL_PumpEvents();SDL_UpdateJoysticks();SDL_FlushEvents(SDL_EVENT_FIRST,SDL_EVENT_LAST);
   bool idle=false;
   {
    std::lock_guard lock(mutex);
    auto now=std::chrono::steady_clock::now();
    if(now>=scan){
     scan=now+std::chrono::milliseconds(500);
     for(auto it=devices.begin();it!=devices.end();){
      if(!SDL_JoystickConnected(it->joystick)){if(it->gamepad)SDL_CloseGamepad(it->gamepad);SDL_CloseJoystick(it->joystick);it=devices.erase(it);}else ++it;
     }
     int count=0;auto* ids=SDL_GetJoysticks(&count);
     for(int i=0;i<count;i++){
      if(std::any_of(devices.begin(),devices.end(),[&](const Device&d){return d.instance==ids[i];}))continue;
      Device d{};d.instance=ids[i];d.joystick=SDL_OpenJoystick(ids[i]);if(!d.joystick)continue;
      if(SDL_IsGamepad(ids[i]))d.gamepad=SDL_OpenGamepad(ids[i]);
      char guid[33];SDL_GUIDToString(SDL_GetJoystickGUID(d.joystick),guid,sizeof(guid));
      const char* serial=SDL_GetJoystickSerial(d.joystick);const char* path=SDL_GetJoystickPath(d.joystick);
      std::string identity=serial&&*serial?serial:path?path:"";
      std::uint64_t hash=14695981039346656037ull;for(unsigned char c:identity){hash^=c;hash*=1099511628211ull;}
      std::snprintf(d.info.id,sizeof(d.info.id),"%s-%016llx",guid,static_cast<unsigned long long>(hash));
      // Identical devices without serial/path are distinguished by attachment order.
      const std::string root_id=d.info.id;int duplicate=0;
      while(std::any_of(devices.begin(),devices.end(),[&](const Device&existing){return std::strcmp(existing.info.id,d.info.id)==0;}))
       std::snprintf(d.info.id,sizeof(d.info.id),"%s-%d",root_id.c_str(),++duplicate);
      const char* name=SDL_GetJoystickName(d.joystick);std::snprintf(d.info.name,sizeof(d.info.name),"%s",name?name:"Controller");
      d.info.buttons=std::clamp(SDL_GetNumJoystickButtons(d.joystick),0,64);
      d.info.axes=std::clamp(SDL_GetNumJoystickAxes(d.joystick),0,16);
      d.info.hats=std::clamp(SDL_GetNumJoystickHats(d.joystick),0,4);
      devices.push_back(d);
     }
     SDL_free(ids);ready=1;
    }
    for(auto&d:devices){
     d.state={};d.state.axis_count=d.info.axes;d.state.hat_count=d.info.hats;
     for(int b=0;b<d.info.buttons;b++)if(SDL_GetJoystickButton(d.joystick,b))d.state.buttons|=1ull<<b;
     for(int a=0;a<d.info.axes;a++)d.state.axes[a]=SDL_GetJoystickAxis(d.joystick,a);
     for(int h=0;h<d.info.hats;h++)d.state.hats[h]=SDL_GetJoystickHat(d.joystick,h);
    }
    idle=devices.empty();
   }
   std::this_thread::sleep_for(std::chrono::milliseconds(idle?50:4));
  }
 }
};
// The DLL stays loaded for the process lifetime. The worker and SDL objects are
// owned by this process-lifetime service, never by an editor window or guest call.
Bridge& Service(){static auto* service=new Bridge;return *service;}
}
BR_API int BR_List(BR_Device* out,int capacity){auto&s=Service();std::lock_guard lock(s.mutex);if(s.ready<=0)return s.ready==0?-2:-1;int count=int(s.devices.size());if(out)for(int i=0;i<std::min(count,capacity);i++)out[i]=s.devices[i].info;return count;}
BR_API int BR_Read(const char* id,BR_State* out){if(!id||!out)return 0;auto&s=Service();std::lock_guard lock(s.mutex);for(auto&d:s.devices)if(std::strcmp(id,d.info.id)==0){*out=d.state;return 1;}return 0;}
static float EvalSingleToken(const BR_State* state,const char* token){
 int index=0,rest=0,full=0,mask=0;
 if(std::sscanf(token,"button:%d",&index)==1){return index>=0&&index<64&&((state->buttons>>index)&1)?1.f:0.f;}
 if(std::sscanf(token,"hat:%d:%d",&index,&mask)==2){return index>=0&&index<state->hat_count&&(state->hats[index]&mask)?1.f:0.f;}
 if(std::sscanf(token,"axis:%d:%d:%d",&index,&rest,&full)==3&&index>=0&&index<state->axis_count&&rest!=full){
  float v=std::clamp(float(state->axes[index]-rest)/float(full-rest),0.f,1.f);
  if(std::abs(rest)<8000&&v<0.15f)return 0.f;
  return v;
 }
 return 0;
}
BR_API float BR_Value(const BR_State* state,const char* token){
 if(!state||!token||!*token)return 0;
 std::string_view sv(token);
 float best=0.f;
 size_t pos=0;
 while(pos<sv.size()){
  size_t next=sv.find('|',pos);
  std::string part(sv.substr(pos,next==std::string_view::npos?sv.size()-pos:next-pos));
  best=std::max(best,EvalSingleToken(state,part.c_str()));
  if(next==std::string_view::npos)break;
  pos=next+1;
 }
 return best;
}
namespace {
const char* GamepadButtonName(SDL_GamepadType type, SDL_GamepadButton btn) {
 const bool is_ps = type == SDL_GAMEPAD_TYPE_PS3 || type == SDL_GAMEPAD_TYPE_PS4 || type == SDL_GAMEPAD_TYPE_PS5;
 const bool is_nintendo = type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_PRO ||
                          type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_LEFT ||
                          type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_RIGHT ||
                          type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_PAIR;
 switch (btn) {
  case SDL_GAMEPAD_BUTTON_SOUTH: return is_ps ? "Cross" : (is_nintendo ? "B" : "A");
  case SDL_GAMEPAD_BUTTON_EAST: return is_ps ? "Circle" : (is_nintendo ? "A" : "B");
  case SDL_GAMEPAD_BUTTON_WEST: return is_ps ? "Square" : (is_nintendo ? "Y" : "X");
  case SDL_GAMEPAD_BUTTON_NORTH: return is_ps ? "Triangle" : (is_nintendo ? "X" : "Y");
  case SDL_GAMEPAD_BUTTON_BACK: return is_ps ? "Share" : (is_nintendo ? "-" : "Back");
  case SDL_GAMEPAD_BUTTON_GUIDE: return is_ps ? "PS" : (is_nintendo ? "Home" : "Guide");
  case SDL_GAMEPAD_BUTTON_START: return is_ps ? "Options" : (is_nintendo ? "+" : "Start");
  case SDL_GAMEPAD_BUTTON_LEFT_STICK: return is_ps ? "L3" : "LS";
  case SDL_GAMEPAD_BUTTON_RIGHT_STICK: return is_ps ? "R3" : "RS";
  case SDL_GAMEPAD_BUTTON_LEFT_SHOULDER: return is_ps ? "L1" : (is_nintendo ? "L" : "LB");
  case SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER: return is_ps ? "R1" : (is_nintendo ? "R" : "RB");
  case SDL_GAMEPAD_BUTTON_DPAD_UP: return "D-Pad Up";
  case SDL_GAMEPAD_BUTTON_DPAD_DOWN: return "D-Pad Down";
  case SDL_GAMEPAD_BUTTON_DPAD_LEFT: return "D-Pad Left";
  case SDL_GAMEPAD_BUTTON_DPAD_RIGHT: return "D-Pad Right";
  case SDL_GAMEPAD_BUTTON_MISC1: return is_ps ? "Mic" : "Share";
  case SDL_GAMEPAD_BUTTON_TOUCHPAD: return "Touchpad";
  default: return nullptr;
 }
}
const char* GamepadAxisName(SDL_GamepadType type, SDL_GamepadAxis axis, bool positive) {
 const bool is_ps = type == SDL_GAMEPAD_TYPE_PS3 || type == SDL_GAMEPAD_TYPE_PS4 || type == SDL_GAMEPAD_TYPE_PS5;
 const bool is_nintendo = type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_PRO ||
                          type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_LEFT ||
                          type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_RIGHT ||
                          type == SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_PAIR;
 switch (axis) {
  case SDL_GAMEPAD_AXIS_LEFTX: return positive ? "L-Stick Right" : "L-Stick Left";
  case SDL_GAMEPAD_AXIS_LEFTY: return positive ? "L-Stick Down" : "L-Stick Up";
  case SDL_GAMEPAD_AXIS_RIGHTX: return positive ? "R-Stick Right" : "R-Stick Left";
  case SDL_GAMEPAD_AXIS_RIGHTY: return positive ? "R-Stick Down" : "R-Stick Up";
  case SDL_GAMEPAD_AXIS_LEFT_TRIGGER: return is_ps ? "L2" : (is_nintendo ? "ZL" : "LT");
  case SDL_GAMEPAD_AXIS_RIGHT_TRIGGER: return is_ps ? "R2" : (is_nintendo ? "ZR" : "RT");
  default: return nullptr;
 }
}
}
BR_API int BR_Label(const char* id,const char* token,char* out,int capacity){
 if(!id||!token||!out||capacity<=0)return 0;
 std::string_view sv(token);
 size_t pipe=sv.find('|');
 std::string first_part(pipe==std::string_view::npos?sv:sv.substr(0,pipe));
 bool is_bidir=(pipe!=std::string_view::npos);
 int index=0,rest=0,full=0,mask=0;
 enum{KIND_NONE,KIND_BTN,KIND_HAT,KIND_AXIS}kind=KIND_NONE;
 if(std::sscanf(first_part.c_str(),"button:%d",&index)==1)kind=KIND_BTN;
 else if(std::sscanf(first_part.c_str(),"hat:%d:%d",&index,&mask)==2)kind=KIND_HAT;
 else if(std::sscanf(first_part.c_str(),"axis:%d:%d:%d",&index,&rest,&full)==3)kind=KIND_AXIS;
 if(kind==KIND_NONE)return 0;
 auto&s=Service();std::lock_guard lock(s.mutex);
 for(auto&d:s.devices){
  if(std::strcmp(id,d.info.id)!=0)continue;
  if(!d.gamepad)return 0;
  SDL_GamepadType type=SDL_GetGamepadType(d.gamepad);
  int count=0;SDL_GamepadBinding**bindings=SDL_GetGamepadBindings(d.gamepad,&count);
  if(!bindings)return 0;
  const char* label=nullptr;
  for(int i=0;i<count;i++){
   const auto*b=bindings[i];if(!b)continue;
   bool match=false;
   if(kind==KIND_BTN&&b->input_type==SDL_GAMEPAD_BINDTYPE_BUTTON&&b->input.button==index)match=true;
   else if(kind==KIND_HAT&&b->input_type==SDL_GAMEPAD_BINDTYPE_HAT&&b->input.hat.hat==index&&(b->input.hat.hat_mask&mask)!=0)match=true;
   else if(kind==KIND_AXIS&&b->input_type==SDL_GAMEPAD_BINDTYPE_AXIS&&b->input.axis.axis==index)match=true;
   if(!match)continue;
   if(b->output_type==SDL_GAMEPAD_BINDTYPE_BUTTON)label=GamepadButtonName(type,b->output.button);
   else if(b->output_type==SDL_GAMEPAD_BINDTYPE_AXIS){
    if(is_bidir){
     switch(b->output.axis.axis){
      case SDL_GAMEPAD_AXIS_LEFTX: label="L-Stick (Left/Right)"; break;
      case SDL_GAMEPAD_AXIS_LEFTY: label="L-Stick (Up/Down)"; break;
      case SDL_GAMEPAD_AXIS_RIGHTX: label="R-Stick (Left/Right)"; break;
      case SDL_GAMEPAD_AXIS_RIGHTY: label="R-Stick (Up/Down)"; break;
      default: label=GamepadAxisName(type,b->output.axis.axis,full>=rest); break;
     }
    } else {
     label=GamepadAxisName(type,b->output.axis.axis,full>=rest);
    }
   }
   if(label)break;
  }
  SDL_free(bindings);
  if(!label)return 0;
  std::snprintf(out,capacity,"%s",label);
  return 1;
 }
 return 0;
}
