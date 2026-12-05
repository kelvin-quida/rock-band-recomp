// InputSystem::RefreshDevices mutates shared DeviceInfo vectors without a
// mutex in this SDK. Rock Band can poll it from multiple guest threads. All input
// imports used by this XEX share this lock, including the guitar caps hook.
#include <windows.h>
#include <algorithm>
#include <atomic>
#include <chrono>
#include <cstdlib>
#include <rex/hook.h>
#include <rex/cvar.h>
#include <rex/input/input.h>
#include "input_lock.h"
#include "physical_input.h"
#include "input_instrument.h"
REXCVAR_DECLARE(bool, keyboard_guitar);
REXCVAR_DECLARE(bool, mnk_mode);
REXCVAR_DEFINE_BOOL(trace_guitar_input, false, "Diagnostics", "Log keyboard guitar input changes");
std::unique_lock<std::recursive_mutex> LockInputApi(){
 static std::recursive_mutex mutex;
 std::unique_lock lock(mutex,std::defer_lock);
 if(!lock.try_lock()){
  lock.lock();
  static std::atomic<bool> reported{false};
  if(!reported.exchange(true))REXLOG_INFO("Concurrent game input queries serialized to protect device list");
 }
 return lock;
}
namespace {
PPCFunc* OriginalInput(const char*name){
 auto*p=reinterpret_cast<PPCFunc*>(GetProcAddress(GetModuleHandleW(L"rexruntime.dll"),name));
 if(!p)REX_FATAL("Missing original input API {}",name);
 return p;
}

void ApplyGuitarHeroControllerState(rex::input::X_INPUT_STATE& state) {
 using namespace std::chrono;
 const std::uint16_t raw = std::uint16_t(state.gamepad.buttons);
 const bool lt = state.gamepad.left_trigger > rex::input::X_INPUT_GAMEPAD_TRIGGER_THRESHOLD;
 const bool rt = state.gamepad.right_trigger > rex::input::X_INPUT_GAMEPAD_TRIGGER_THRESHOLD;
 const bool lb = (raw & rex::input::X_INPUT_GAMEPAD_LEFT_SHOULDER) != 0;
 const bool rb = (raw & rex::input::X_INPUT_GAMEPAD_RIGHT_SHOULDER) != 0;
 const bool a = (raw & rex::input::X_INPUT_GAMEPAD_A) != 0;
 const bool b = (raw & rex::input::X_INPUT_GAMEPAD_B) != 0;

 // Guitar Hero Xbox 360 gamepad layout: LT=Green, LB=Red, RB=Yellow, RT=Blue, A=Orange.
 std::uint16_t frets = 0;
 if (lt) frets |= rex::input::X_INPUT_GAMEPAD_A;
 if (lb) frets |= rex::input::X_INPUT_GAMEPAD_B;
 if (rb) frets |= rex::input::X_INPUT_GAMEPAD_Y;
 if (rt) frets |= rex::input::X_INPUT_GAMEPAD_X;
 if (a)  frets |= rex::input::X_INPUT_GAMEPAD_LEFT_SHOULDER;

 static std::uint16_t prev_frets = 0;
 static bool use_strum_up = false;
 static steady_clock::time_point strum_until{};
 const auto now = steady_clock::now();
 if ((frets & ~prev_frets) != 0) {
  use_strum_up = !use_strum_up;
  strum_until = now + milliseconds(35);
 }
 prev_frets = frets;

 std::uint16_t out_buttons = frets;
 if (b) out_buttons |= rex::input::X_INPUT_GAMEPAD_B;
 out_buttons |= (raw & (rex::input::X_INPUT_GAMEPAD_DPAD_UP |
                        rex::input::X_INPUT_GAMEPAD_DPAD_DOWN |
                        rex::input::X_INPUT_GAMEPAD_DPAD_LEFT |
                        rex::input::X_INPUT_GAMEPAD_DPAD_RIGHT |
                        rex::input::X_INPUT_GAMEPAD_START |
                        rex::input::X_INPUT_GAMEPAD_BACK));
 if (now < strum_until) {
  out_buttons |= use_strum_up ? rex::input::X_INPUT_GAMEPAD_DPAD_UP
                              : rex::input::X_INPUT_GAMEPAD_DPAD_DOWN;
 }

 const std::int32_t lx = std::abs(std::int32_t(std::int16_t(state.gamepad.thumb_lx)));
 const std::int32_t ly = std::abs(std::int32_t(std::int16_t(state.gamepad.thumb_ly)));
 const std::int32_t stick = std::max(lx, ly);
 constexpr std::int32_t kDeadzone = rex::input::X_INPUT_GAMEPAD_LEFT_THUMB_DEADZONE;
 std::int16_t whammy = INT16_MIN;
 if (stick > kDeadzone) {
  const float norm = std::clamp(float(stick - kDeadzone) / float(32767 - kDeadzone), 0.0f, 1.0f);
  whammy = static_cast<std::int16_t>(-32768 + norm * 65535.0f);
 }

 state.gamepad.buttons = out_buttons;
 state.gamepad.left_trigger = 0;
 state.gamepad.right_trigger = 0;
 state.gamepad.thumb_lx = 0;
 state.gamepad.thumb_ly = 0;
 state.gamepad.thumb_rx = whammy;
 state.gamepad.thumb_ry = 0;
}
}
#define SERIAL_INPUT(name) REX_HOOK_RAW(name){static auto*original=OriginalInput(#name);auto lock=LockInputApi();original(ctx,base);}
REX_HOOK_RAW(__imp__XamInputGetState) {
 static auto* original=OriginalInput("__imp__XamInputGetState");
 auto lock=LockInputApi();
 if(PhysicalInputState(ctx,base))return;
 const auto user=ctx.r3.u32,flags=ctx.r4.u32,address=ctx.r5.u32;
 original(ctx,base);
 if(!REXCVAR_GET(keyboard_guitar)||ctx.r3.u32!=0||!address)return;
 if(!ControllerSelected()&&!REXCVAR_GET(mnk_mode))return;
 if(user!=0&&(user&0xffu)!=0xffu&&(flags&(1u<<30))==0)return;
 auto& state=*reinterpret_cast<rex::input::X_INPUT_STATE*>(base+address);
 if(ControllerSelected()) {
  ApplyGuitarHeroControllerState(state);
 } else {
  // Preserve the Xbox guitar axis convention used by the Beatles port:
  // -(RX + 1) / 2. A gamepad's centered RX=0 is already half a whammy.
  // The keyboard supplies a positive RX while held; the guitar rests at -1.
  state.gamepad.thumb_rx=DrumsSelected()?0:(int16_t(state.gamepad.thumb_rx)>0?INT16_MAX:INT16_MIN);
 }
 if(REXCVAR_GET(trace_guitar_input)) {
  static int last_buttons=-1,last_whammy=0;
  const int buttons=uint16_t(state.gamepad.buttons),whammy=int16_t(state.gamepad.thumb_rx);
  if(buttons!=last_buttons||whammy!=last_whammy) {
   REXLOG_INFO("GUITAR input: buttons={:04X}, whammy={}, energy={}",buttons,whammy,(buttons&0x20)!=0);
   last_buttons=buttons;last_whammy=whammy;
  }
 }
}
SERIAL_INPUT(__imp__XamInputSetState)

