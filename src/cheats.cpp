// Runtime cheat hooks controlled by rockband1.toml CVARs.
#include <cstdint>
#include <cstring>
#include <intrin.h>
#include <rex/cvar.h>
#include <rex/hook.h>
#include <rex/logging.h>
#include <rex/ppc/context.h>

REXCVAR_DEFINE_BOOL(cheat_unlock_all_songs, false, "Cheats",
                    "Unlock all songs in Quickplay without disabling saves");
REXCVAR_DEFINE_BOOL(cheat_unlock_all_venues, false, "Cheats",
                    "Unlock all venue types in Tour mode");
REXCVAR_DEFINE_BOOL(cheat_unlock_all_outfits, false, "Cheats",
                    "Unlock all outfits in the Rock Shop");
REXCVAR_DEFINE_BOOL(cheat_no_fail, false, "Cheats",
                    "Prevent failing a song when the crowd meter empties");
REXCVAR_DEFINE_BOOL(cheat_autoplay, false, "Cheats",
                    "Automatically play notes (bot mode)");
REXCVAR_DEFINE_DOUBLE(cheat_breakneck_speed, 1.0, "Cheats",
                      "Note track scroll speed multiplier (1.0, 1.25, 1.5, 1.75, 2.0)");
REXCVAR_DEFINE_BOOL(cheat_unlimited_overdrive, false, "Cheats",
                    "Keep Band Energy / Overdrive at 100%");
REXCVAR_DEFINE_BOOL(cheat_performance_mode, false, "Cheats",
                    "Hide the note track and HUD during songs");

extern "C" {
void __imp__sub_82431AC8(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_823E0010(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_823DFCC8(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82450C78(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82456080(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82452890(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82458658(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_8245B580(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82460098(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82430E20(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82252190(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_824428D0(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82801BD8(PPCContext& __restrict ctx, uint8_t* base);
}

// SongMgr::IsSongUnlocked
REX_HOOK_RAW(sub_82431AC8) {
  if (REXCVAR_GET(cheat_unlock_all_songs)) {
    ctx.r3.u64 = 1;
    return;
  }
  __imp__sub_82431AC8(ctx, base);
}

// TourBand / TourChar::IsVenueTypeUnlocked
REX_HOOK_RAW(sub_823E0010) {
  if (REXCVAR_GET(cheat_unlock_all_venues)) {
    ctx.r3.u64 = 1;
    return;
  }
  __imp__sub_823E0010(ctx, base);
}

// TourChar::HasOutfit
REX_HOOK_RAW(sub_823DFCC8) {
  if (REXCVAR_GET(cheat_unlock_all_outfits)) {
    ctx.r3.u64 = 1;
    return;
  }
  __imp__sub_823DFCC8(ctx, base);
}

// Player::Lose
REX_HOOK_RAW(sub_82450C78) {
  if (REXCVAR_GET(cheat_no_fail)) {
    return;
  }
  __imp__sub_82450C78(ctx, base);
}

// GemPlayer::Poll - ensure AutoPlay is enabled on the player and controller
REX_HOOK_RAW(sub_82456080) {
  if (REXCVAR_GET(cheat_autoplay) && ctx.r3.u32 != 0 &&
      base[ctx.r3.u32 + 316] == 0) {
    PPCContext saved = ctx;
    ctx.r4.u64 = 1;
    __imp__sub_82452890(ctx, base);
    ctx = saved;
  }
  __imp__sub_82456080(ctx, base);
}

// GemPlayer::AutoPlay
REX_HOOK_RAW(sub_82458658) {
  if (REXCVAR_GET(cheat_autoplay)) {
    ctx.r3.u64 = 1;
    return;
  }
  __imp__sub_82458658(ctx, base);
}

// VocalPlayer::SetAutoPlay
REX_HOOK_RAW(sub_8245B580) {
  if (REXCVAR_GET(cheat_autoplay)) {
    ctx.r4.u64 = 1;
  }
  __imp__sub_8245B580(ctx, base);
}

// VocalPlayer::AutoPlay
REX_HOOK_RAW(sub_82460098) {
  if (REXCVAR_GET(cheat_autoplay)) {
    ctx.r3.u64 = 1;
    return;
  }
  __imp__sub_82460098(ctx, base);
}

// SongMgr::SongScrollSpeed (vocals)
REX_HOOK_RAW(sub_82430E20) {
  __imp__sub_82430E20(ctx, base);
  const double speed = REXCVAR_GET(cheat_breakneck_speed);
  if (speed > 0.1 && speed != 1.0) {
    ctx.f1.f64 *= speed;
  }
}

namespace {
float ReadGuestFloat(const uint8_t* base, uint32_t addr) {
  uint32_t be = 0;
  std::memcpy(&be, base + addr, 4);
  uint32_t host = _byteswap_ulong(be);
  float f = 0.0f;
  std::memcpy(&f, &host, 4);
  return f;
}

void WriteGuestFloat(uint8_t* base, uint32_t addr, float f) {
  uint32_t host = 0;
  std::memcpy(&host, &f, 4);
  const uint32_t be = _byteswap_ulong(host);
  std::memcpy(base + addr, &be, 4);
}
}  // namespace

// TrackDir::SyncProperty - scale y_per_second when set by DTA scripts
REX_HOOK_RAW(sub_82252190) {
  const uint32_t obj = ctx.r3.u32;
  const uint32_t op = ctx.r7.u32;
  uint32_t before_be = 0;
  if (obj > 564u) {
    std::memcpy(&before_be, base + (obj - 32u), 4);
  }
  __imp__sub_82252190(ctx, base);
  const double speed = REXCVAR_GET(cheat_breakneck_speed);
  if (obj > 564u && op != 1u && speed > 0.1 && speed != 1.0) {
    uint32_t after_be = 0;
    std::memcpy(&after_be, base + (obj - 32u), 4);
    if (after_be != before_be) {
      const float yps = ReadGuestFloat(base, obj - 32u);
      const float scaled = yps * static_cast<float>(speed);
      WriteGuestFloat(base, obj - 32u, scaled);
      REXLOG_INFO("[Cheats] TrackDir y_per_second scaled: {} -> {} (mult={})",
                  yps, scaled, speed);
    }
  }
}

// Band::SetBandEnergy
REX_HOOK_RAW(sub_824428D0) {
  if (REXCVAR_GET(cheat_unlimited_overdrive)) {
    ctx.f1.f64 = 1.0;
  }
  __imp__sub_824428D0(ctx, base);
}

// TrackPanelDir::Draw
REX_HOOK_RAW(sub_82801BD8) {
  if (REXCVAR_GET(cheat_performance_mode)) {
    return;
  }
  __imp__sub_82801BD8(ctx, base);
}
