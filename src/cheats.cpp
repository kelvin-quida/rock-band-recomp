// Runtime cheat hooks controlled by rockband1.toml CVARs.
#ifndef NOMINMAX
#define NOMINMAX
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <windows.h>
#include <bcrypt.h>
#include "diagnostics.h"
#include <algorithm>
#include <array>
#include <cctype>
#include <cstdint>
#include <cstring>
#include <intrin.h>
#include <memory>
#include <mutex>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <unordered_set>
#include <vector>
#include <rex/cvar.h>
#include <rex/filesystem/entry.h>
#include <rex/filesystem/file.h>
#include <rex/hook.h>
#include <rex/logging.h>
#include <rex/ppc/context.h>
#include <rex/system/kernel_state.h>
#include <rex/system/xfile.h>

#pragma comment(lib, "bcrypt.lib")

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
REXCVAR_DEFINE_BOOL(skip_intro, false, "UI",
                    "Skip the intro movie (rb_cinematic.bik) on startup");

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
void __imp__sub_824315A8(PPCContext& __restrict ctx, uint8_t* base);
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

namespace {
std::mutex g_dlc_io_mutex;
std::unordered_set<uint32_t> g_songs_dta_handles;

struct MoggStreamState {
  uint32_t version = 0;
  uint32_t ogg_offset = 0;
  std::array<uint8_t, 16> nonce{};
  BCRYPT_KEY_HANDLE key_handle = nullptr;
  bool has_head28_override = false;
  std::array<uint8_t, 28> head28{};
  std::mutex lock;
};

std::unordered_map<uint32_t, std::shared_ptr<MoggStreamState>> g_mogg_handles;

BCRYPT_ALG_HANDLE GetAesEcbProvider() {
  static BCRYPT_ALG_HANDLE alg = []() -> BCRYPT_ALG_HANDLE {
    BCRYPT_ALG_HANDLE h = nullptr;
    if (BCryptOpenAlgorithmProvider(&h, BCRYPT_AES_ALGORITHM, nullptr, 0) != 0) {
      return nullptr;
    }
    wchar_t mode[] = BCRYPT_CHAIN_MODE_ECB;
    if (BCryptSetProperty(h, BCRYPT_CHAINING_MODE,
                          reinterpret_cast<PUCHAR>(mode), sizeof(mode), 0) != 0) {
      BCryptCloseAlgorithmProvider(h, 0);
      return nullptr;
    }
    return h;
  }();
  return alg;
}

bool Aes128EcbCrypt(BCRYPT_KEY_HANDLE key_handle, const uint8_t* in_buf,
                    uint8_t* out_buf, ULONG len, bool encrypt) {
  ULONG out_len = 0;
  const NTSTATUS st =
      encrypt ? BCryptEncrypt(key_handle, const_cast<PUCHAR>(in_buf), len,
                              nullptr, nullptr, 0, out_buf, len, &out_len, 0)
              : BCryptDecrypt(key_handle, const_cast<PUCHAR>(in_buf), len,
                              nullptr, nullptr, 0, out_buf, len, &out_len, 0);
  return st == 0 && out_len == len;
}

bool Aes128EcbOneShot(const uint8_t key[16], const uint8_t in_block[16],
                      uint8_t out_block[16], bool encrypt) {
  BCRYPT_ALG_HANDLE alg = GetAesEcbProvider();
  if (!alg) return false;
  BCRYPT_KEY_HANDLE hKey = nullptr;
  if (BCryptGenerateSymmetricKey(alg, &hKey, nullptr, 0,
                                 const_cast<PUCHAR>(key), 16, 0) != 0) {
    return false;
  }
  const bool ok = Aes128EcbCrypt(hKey, in_block, out_block, 16, encrypt);
  BCryptDestroyKey(hKey);
  return ok;
}

inline uint32_t MoggLcg(uint32_t x) {
  return x * 0x19660Du + 0x3C6EF35Fu;
}

inline uint8_t RotR8(uint8_t x, uint32_t n) {
  n &= 7u;
  return static_cast<uint8_t>((x >> n) | (x << ((8u - n) & 7u)));
}

inline uint8_t RotL8(uint8_t x, uint32_t n) {
  n &= 7u;
  return static_cast<uint8_t>((x << n) | (x >> ((8u - n) & 7u)));
}

uint8_t MoggOFunc(uint8_t a1_u, uint8_t a2_u, uint8_t op) {
  const int32_t a1 = a1_u;
  const int32_t a2 = a2_u;
  auto bnot = [](int32_t v) -> int32_t { return v == 0 ? 1 : 0; };
  auto s_sar = [](int32_t a, int32_t b) -> int32_t {
    return (a >> (b & 7 & 31)) | (a << ((-b) & 7 & 31));
  };
  int32_t ret = 0;
  switch (op) {
    case 0:  ret = a2 + RotR8(a1_u, static_cast<uint32_t>(bnot(a2))); break;
    case 1:  ret = a2 + RotR8(a1_u, 3); break;
    case 2:  ret = a2 + RotL8(a1_u, 1); break;
    case 3:  ret = a2 ^ s_sar(a1, a2); break;
    case 4:  ret = a2 ^ RotL8(a1_u, 4); break;
    case 5:  ret = a2 + (a2 ^ RotR8(a1_u, 3)); break;
    case 6:  ret = a2 + RotL8(a1_u, 2); break;
    case 7:  ret = a2 + bnot(a1); break;
    case 8:  ret = a2 ^ RotR8(a1_u, static_cast<uint32_t>(bnot(a2))); break;
    case 9:  ret = a2 ^ (a2 + RotL8(a1_u, 3)); break;
    case 10: ret = a2 + RotL8(a1_u, 3); break;
    case 11: ret = a2 + RotL8(a1_u, 4); break;
    case 12: ret = a1 ^ a2; break;
    case 13: ret = a2 ^ bnot(a1); break;
    case 14: ret = a2 ^ (a2 + RotR8(a1_u, 3)); break;
    case 15: ret = a2 ^ RotL8(a1_u, 3); break;
    case 16: ret = a2 ^ RotL8(a1_u, 2); break;
    case 17: ret = a2 + (a2 ^ RotL8(a1_u, 3)); break;
    case 18: ret = a2 + (a1 ^ a2); break;
    case 19: ret = a1 + a2; break;
    case 20: ret = a2 ^ RotR8(a1_u, 3); break;
    case 21: ret = a2 ^ (a1 + a2); break;
    case 22: ret = RotR8(a1_u, static_cast<uint32_t>(bnot(a2))); break;
    case 23: ret = a2 + RotR8(a1_u, 1); break;
    case 24: ret = s_sar(a1, a2); break;
    case 25: ret = (a1 == 0) ? ((a2 == 0) ? 128 : 1) : 0; break;
    case 26: ret = a2 + RotR8(a1_u, 2); break;
    case 27: ret = a2 ^ RotR8(a1_u, 1); break;
    case 28: ret = MoggOFunc(static_cast<uint8_t>(~a1), a2_u, 24); break;
    case 29: ret = a2 ^ RotR8(a1_u, 2); break;
    case 30: ret = a2 + s_sar(a1, a2); break;
    case 31: ret = a2 ^ RotL8(a1_u, 1); break;
    case 32: ret = ((a1 << 8 | 170 | (a1 ^ 255)) >> 4) ^ a2; break;
    case 33: ret = (((a1 ^ 255) | (a1 << 8)) >> 3) ^ a2; break;
    case 34: ret = (((a1 << 8) ^ 65280 | a1) >> 2) ^ a2; break;
    case 35: ret = (((a1 ^ 92) | (a1 << 8)) >> 5) ^ a2; break;
    case 36: ret = ((a1 << 8 | 101 | (a1 ^ 60)) >> 2) ^ a2; break;
    case 37: ret = (((a1 ^ 54) | (a1 << 8)) >> 2) ^ a2; break;
    case 38: ret = (((a1 ^ 54) | (a1 << 8)) >> 4) ^ a2; break;
    case 39: ret = (((a1 ^ 92) | (a1 << 8) | 54) >> 1) ^ a2; break;
    case 40: ret = (((a1 ^ 255) | (a1 << 8)) >> 5) ^ a2; break;
    case 41: ret = (((~a1) << 8 | a1) >> 6) ^ a2; break;
    case 42: ret = (((a1 ^ 92) | (a1 << 8)) >> 3) ^ a2; break;
    case 43: ret = (((a1 ^ 60) | 101 | (a1 << 8)) >> 5) ^ a2; break;
    case 44: ret = (((a1 ^ 54) | (a1 << 8)) >> 1) ^ a2; break;
    case 45: ret = (((a1 ^ 101) | (a1 << 8) | 60) >> 6) ^ a2; break;
    case 46: ret = (((a1 ^ 92) | (a1 << 8)) >> 2) ^ a2; break;
    case 47: ret = (((a2 ^ 170) | (a2 << 8) | 255) >> 3) ^ a1; break;
    case 48: ret = (((a1 ^ 99) | (a1 << 8) | 92) >> 6) ^ a2; break;
    case 49: ret = (((a1 ^ 92) | (a1 << 8) | 54) >> 7) ^ a2; break;
    case 50: ret = (((a1 ^ 92) | (a1 << 8)) >> 6) ^ a2; break;
    case 51: ret = (((a1 << 8) ^ 65280 | a1) >> 3) ^ a2; break;
    case 52: ret = (((a1 ^ 255) | (a1 << 8)) >> 6) ^ a2; break;
    case 53: ret = (((a1 << 8) ^ 65280 | a1) >> 5) ^ a2; break;
    case 54: ret = (((a1 ^ 60) | 101 | (a1 << 8)) >> 4) ^ a2; break;
    case 55: ret = (((a1 ^ 99) | (a1 << 8) | 92) >> 3) ^ a2; break;
    case 56: ret = (((a1 ^ 99) | (a1 << 8) | 92) >> 5) ^ a2; break;
    case 57: ret = (((a1 ^ 175) | (a1 << 8) | 250) >> 5) ^ a2; break;
    case 58: ret = (((a1 ^ 92) | (a1 << 8) | 54) >> 5) ^ a2; break;
    case 59: ret = (((a1 ^ 92) | (a1 << 8) | 54) >> 3) ^ a2; break;
    case 60: ret = (((a1 ^ 54) | (a1 << 8)) >> 3) ^ a2; break;
    case 61: ret = (((a1 ^ 99) | (a1 << 8) | 92) >> 4) ^ a2; break;
    case 62: ret = (((a1 ^ 255) | (a1 << 8) | 175) >> 6) ^ a2; break;
    case 63: ret = (((a1 ^ 255) | (a1 << 8)) >> 2) ^ a2; break;
    default: break;
  }
  return static_cast<uint8_t>(ret & 0xFF);
}

std::array<uint8_t, 16> DeriveMoggCtrKey(uint32_t version, uint32_t magic_a,
                                         uint32_t magic_b,
                                         const uint8_t key_mask[16],
                                         uint64_t key_index_raw,
                                         bool x360_path) {
  static constexpr uint8_t kHvKeys[4][16] = {
      {0x01, 0x22, 0x00, 0x38, 0xd2, 0x01, 0x78, 0x8b, 0xdd, 0xcd, 0xd0, 0xf0,
       0xfe, 0x3e, 0x24, 0x7f},  // 0x0C / 0x0D
      {0x51, 0x73, 0xad, 0xe5, 0xb3, 0x99, 0xb8, 0x61, 0x58, 0x1a, 0xf9, 0xb8,
       0x1e, 0xa7, 0xbe, 0xbf},  // 0x0E
      {0xc6, 0x22, 0x94, 0x30, 0xd8, 0x3c, 0x84, 0x14, 0x08, 0x73, 0x7c, 0xf2,
       0x23, 0xf6, 0xeb, 0x5a},  // 0x0F
      {0x02, 0x1a, 0x83, 0xf3, 0x97, 0xe9, 0xd4, 0xb8, 0x06, 0x74, 0x14, 0x6b,
       0x30, 0x4c, 0x00, 0x91},  // 0x10
  };
  static constexpr uint8_t kHiddenKeys[12][32] = {
      {0x7f, 0x95, 0x5b, 0x9d, 0x94, 0xba, 0x12, 0xf1, 0xd7, 0x5a, 0x67,
       0xd9, 0x16, 0x45, 0x28, 0xdd, 0x61, 0x55, 0x55, 0xaf, 0x23, 0x91,
       0xd6, 0x0a, 0x3a, 0x42, 0x81, 0x18, 0xb4, 0xf7, 0xf3, 0x04},
      {0x78, 0x96, 0x5d, 0x92, 0x92, 0xb0, 0x47, 0xac, 0x8f, 0x5b, 0x6d,
       0xdc, 0x1c, 0x41, 0x7e, 0xda, 0x6a, 0x55, 0x53, 0xaf, 0x20, 0xc8,
       0xdc, 0x0a, 0x66, 0x43, 0xdd, 0x1c, 0xb2, 0xa5, 0xa4, 0x0c},
      {0x7e, 0x92, 0x5c, 0x93, 0x90, 0xed, 0x4a, 0xad, 0x8b, 0x07, 0x36,
       0xd3, 0x10, 0x41, 0x78, 0x8f, 0x60, 0x08, 0x55, 0xa8, 0x26, 0xcf,
       0xd0, 0x0f, 0x65, 0x11, 0x84, 0x45, 0xb1, 0xa0, 0xfa, 0x57},
      {0x79, 0x97, 0x0b, 0x90, 0x92, 0xb0, 0x44, 0xad, 0x8a, 0x0e, 0x60,
       0xd9, 0x14, 0x11, 0x7e, 0x8d, 0x35, 0x5d, 0x5c, 0xfb, 0x21, 0x9c,
       0xd3, 0x0e, 0x32, 0x40, 0xd1, 0x48, 0xb8, 0xa7, 0xa1, 0x0d},
      {0x28, 0xc3, 0x5d, 0x97, 0xc1, 0xec, 0x42, 0xf1, 0xdc, 0x5d, 0x37,
       0xda, 0x14, 0x47, 0x79, 0x8a, 0x32, 0x5c, 0x54, 0xf2, 0x72, 0x9d,
       0xd3, 0x0d, 0x67, 0x4c, 0xd6, 0x49, 0xb4, 0xa2, 0xf3, 0x50},
      {0x28, 0x96, 0x5e, 0x95, 0xc5, 0xe9, 0x45, 0xad, 0x8a, 0x5d, 0x64,
       0x8e, 0x17, 0x40, 0x2e, 0x87, 0x36, 0x58, 0x06, 0xfd, 0x75, 0x90,
       0xd0, 0x5f, 0x3a, 0x40, 0xd4, 0x4c, 0xb0, 0xf7, 0xa7, 0x04},
      {0x2c, 0x96, 0x01, 0x96, 0x9b, 0xbc, 0x15, 0xa6, 0xde, 0x0e, 0x65,
       0x8d, 0x17, 0x47, 0x2f, 0xdd, 0x63, 0x54, 0x55, 0xaf, 0x76, 0xca,
       0x84, 0x5f, 0x62, 0x44, 0x80, 0x4a, 0xb3, 0xf4, 0xf4, 0x0c},
      {0x7e, 0xc4, 0x0e, 0xc6, 0x9a, 0xeb, 0x43, 0xa0, 0xdb, 0x0a, 0x64,
       0xdf, 0x1c, 0x42, 0x24, 0x89, 0x63, 0x5c, 0x55, 0xf3, 0x71, 0x90,
       0xdc, 0x5d, 0x60, 0x40, 0xd1, 0x4d, 0xb2, 0xa3, 0xa7, 0x0d},
      {0x2c, 0x9a, 0x0b, 0x90, 0x9a, 0xbe, 0x47, 0xa7, 0x88, 0x5a, 0x6d,
       0xdf, 0x13, 0x1d, 0x2e, 0x8b, 0x60, 0x5e, 0x55, 0xf2, 0x74, 0x9c,
       0xd7, 0x0e, 0x60, 0x40, 0x80, 0x1c, 0xb7, 0xa1, 0xf4, 0x02},
      {0x28, 0x96, 0x5b, 0x95, 0xc1, 0xe9, 0x40, 0xa3, 0x8f, 0x0c, 0x32,
       0xdf, 0x43, 0x1d, 0x24, 0x8d, 0x61, 0x09, 0x54, 0xab, 0x27, 0x9a,
       0xd3, 0x58, 0x60, 0x16, 0x84, 0x4f, 0xb3, 0xa4, 0xf3, 0x0d},
      {0x25, 0x93, 0x08, 0xc0, 0x9a, 0xbd, 0x10, 0xa2, 0xd6, 0x09, 0x60,
       0x8f, 0x11, 0x1d, 0x7a, 0x8f, 0x63, 0x0b, 0x5d, 0xf2, 0x21, 0xec,
       0xd7, 0x08, 0x62, 0x40, 0x84, 0x49, 0xb0, 0xad, 0xf2, 0x07},
      {0x29, 0xc3, 0x0c, 0x96, 0x96, 0xeb, 0x10, 0xa0, 0xda, 0x59, 0x32,
       0xd3, 0x17, 0x41, 0x25, 0xdc, 0x63, 0x08, 0x04, 0xae, 0x77, 0xcb,
       0x84, 0x5a, 0x60, 0x4d, 0xdd, 0x45, 0xb5, 0xf4, 0xa0, 0x05},
  };

  std::array<uint8_t, 32> masher{};
  uint32_t mw = 0xEB;
  for (size_t i = 0; i < 8; ++i) {
    mw = mw * 0x19660Eu + 0x3C6EF35Fu;
    std::memcpy(&masher[i * 4], &mw, 4);
  }

  const size_t idx =
      static_cast<size_t>(key_index_raw % 6u) + (x360_path ? 6u : 0u);
  std::array<uint8_t, 32> hidden{};
  std::memcpy(hidden.data(), kHiddenKeys[idx], 32);

  auto roll = [](size_t x) -> size_t { return (x + 0x13u) % 0x20u; };
  for (int r = 0; r < 14; ++r) {
    for (size_t i = 0; i < 8; ++i) {
      std::swap(hidden[roll(i << 2)], hidden[i * 4 + 2]);
      std::swap(hidden[roll(i * 4 + 3)], hidden[i * 4 + 1]);
    }
    for (size_t i = 0; i < 8; ++i) {
      std::swap(hidden[(7 - i) * 4 + 1], hidden[i * 4 + 2]);
      std::swap(hidden[(7 - i) * 4], hidden[i * 4 + 3]);
    }
    for (size_t i = 0; i < 8; ++i) {
      std::swap(hidden[roll((7 - i) * 4 + 1)], hidden[i * 4 + 2]);
      std::swap(hidden[(7 - i) * 4], hidden[i * 4 + 3]);
    }
    for (size_t i = 0; i < 8; ++i) {
      std::swap(hidden[(7 - i) * 4 + 1], hidden[i * 4 + 2]);
      std::swap(hidden[roll((7 - i) * 4)], hidden[i * 4 + 3]);
    }
    for (size_t i = 0; i < 8; ++i) {
      std::swap(hidden[(7 - i) * 4 + 1], hidden[roll(i * 4 + 2)]);
      std::swap(hidden[(7 - i) * 4], hidden[i * 4 + 3]);
    }
    for (size_t i = 0; i < 8; ++i) {
      std::swap(hidden[(7 - i) * 4 + 1], hidden[i * 4 + 2]);
      std::swap(hidden[(7 - i) * 4], hidden[roll(i * 4 + 3)]);
    }
  }

  auto hex_nib = [](uint8_t c) -> uint8_t {
    if (c >= 'a' && c <= 'f') return static_cast<uint8_t>(c - 'a' + 10);
    if (c >= 'A' && c <= 'F') return static_cast<uint8_t>(c - 'A' + 10);
    return static_cast<uint8_t>(c - '0');
  };
  std::array<uint8_t, 16> raw_key{};
  for (size_t i = 0; i < 16; ++i) {
    const uint8_t hi = static_cast<uint8_t>(hidden[i * 2] ^ masher[i * 2]);
    const uint8_t lo =
        static_cast<uint8_t>(hidden[i * 2 + 1] ^ masher[i * 2 + 1]);
    raw_key[i] = static_cast<uint8_t>((hex_nib(hi) << 4) | hex_nib(lo));
  }

  uint32_t num1 = magic_a;
  const uint32_t num2 = magic_b;
  std::array<uint8_t, 64> used{};
  std::array<uint8_t, 64> op_tbl{};
  std::array<int32_t, 256> arr2{};
  uint32_t ma = magic_a;
  for (size_t i = 0; i < 256; ++i) {
    arr2[i] = static_cast<int32_t>(static_cast<uint8_t>(ma) >> 3);
    ma = MoggLcg(ma);
  }
  uint32_t mb = magic_b == 0 ? 0x303Fu : magic_b;
  for (size_t i = 0; i < 32; ++i) {
    uint32_t num = 0;
    do {
      mb = MoggLcg(mb);
      num = (mb >> 2) & 0x1Fu;
    } while (used[num] != 0);
    op_tbl[i] = static_cast<uint8_t>(num);
    used[num] = 1;
  }

  std::array<int32_t, 256> arr4{};
  ma = num2;
  for (size_t i = 0; i < 256; ++i) {
    arr4[i] = static_cast<int32_t>((static_cast<uint8_t>(ma) >> 2) & 0x3Fu);
    ma = MoggLcg(ma);
  }
  const auto& arr3 = (version > 13u) ? arr4 : arr2;
  if (version > 13u) {
    for (size_t i = 32; i < 64; ++i) {
      uint32_t num = 0;
      do {
        num1 = MoggLcg(num1);
        num = ((num1 >> 2) & 0x1Fu) + 0x20u;
      } while (used[num] != 0);
      op_tbl[i] = static_cast<uint8_t>(num);
      used[num] = 1;
    }
  }

  std::array<uint8_t, 16> grind = raw_key;
  for (size_t j = 0; j < 16; ++j) {
    uint8_t v = grind[j];
    for (size_t k = 0; k < 16; k += 2) {
      v = MoggOFunc(v, grind[k + 1], op_tbl[arr3[grind[k]]]);
    }
    grind[j] = v;
  }

  std::array<uint8_t, 16> unmasked{};
  if (x360_path) {
    size_t hv_idx = 1;
    if (version <= 13u) hv_idx = 0;
    else if (version == 14u) hv_idx = 1;
    else if (version == 15u) hv_idx = 2;
    else hv_idx = 3;
    if (!Aes128EcbOneShot(kHvKeys[hv_idx], key_mask, unmasked.data(), false)) {
      return {};
    }
  } else {
    std::memcpy(unmasked.data(), key_mask, 16);
  }

  std::array<uint8_t, 16> ctr_key{};
  for (size_t i = 0; i < 16; ++i) {
    ctr_key[i] = static_cast<uint8_t>(grind[i] ^ unmasked[i]);
  }
  return ctr_key;
}

void DecryptMoggCtrRange(BCRYPT_KEY_HANDLE key_handle,
                         const std::array<uint8_t, 16>& nonce,
                         uint64_t ogg_pos, uint8_t* dst, size_t count) {
  if (!key_handle || count == 0) return;
  const uint64_t start_blk = ogg_pos >> 4;
  const size_t intra = static_cast<size_t>(ogg_pos & 15u);
  const size_t num_blks = (intra + count + 15u) >> 4;

  uint64_t nonce_lo = 0;
  uint64_t nonce_hi = 0;
  std::memcpy(&nonce_lo, nonce.data(), 8);
  std::memcpy(&nonce_hi, nonce.data() + 8, 8);

  std::vector<uint8_t> ctr_buf(num_blks * 16u);
  for (size_t b = 0; b < num_blks; ++b) {
    const uint64_t lo = nonce_lo + start_blk + b;
    const uint64_t hi = nonce_hi + ((lo < nonce_lo) ? 1ull : 0ull);
    std::memcpy(ctr_buf.data() + b * 16u, &lo, 8);
    std::memcpy(ctr_buf.data() + b * 16u + 8u, &hi, 8);
  }
  if (!Aes128EcbCrypt(key_handle, ctr_buf.data(), ctr_buf.data(),
                      static_cast<ULONG>(ctr_buf.size()), true)) {
    return;
  }
  for (size_t i = 0; i < count; ++i) {
    dst[i] ^= ctr_buf[intra + i];
  }
}

bool ContainsCaseInsensitive(std::string_view haystack, std::string_view needle) {
  if (haystack.size() < needle.size()) return false;
  auto it = std::search(
      haystack.begin(), haystack.end(), needle.begin(), needle.end(),
      [](char a, char b) {
        return std::tolower(static_cast<unsigned char>(a)) ==
               std::tolower(static_cast<unsigned char>(b));
      });
  return it != haystack.end();
}

bool EndsWithCaseInsensitive(std::string_view str, std::string_view suffix) {
  if (str.size() < suffix.size()) return false;
  std::string_view tail = str.substr(str.size() - suffix.size());
  for (size_t i = 0; i < suffix.size(); ++i) {
    if (std::tolower(static_cast<unsigned char>(tail[i])) !=
        std::tolower(static_cast<unsigned char>(suffix[i]))) {
      return false;
    }
  }
  return true;
}

std::string_view ReadGuestObjectPath(const PPCContext& ctx, const uint8_t* base) {
  const uint32_t obj_attrs = ctx.r5.u32;
  if (!obj_attrs) return {};
  const uint32_t name_ptr =
      *reinterpret_cast<const rex::be<uint32_t>*>(base + obj_attrs + 4u);
  if (!name_ptr) return {};
  const uint16_t len =
      *reinterpret_cast<const rex::be<uint16_t>*>(base + name_ptr);
  const uint32_t str_ptr =
      *reinterpret_cast<const rex::be<uint32_t>*>(base + name_ptr + 4u);
  if (!str_ptr || len == 0 || len > 512) return {};
  return std::string_view(reinterpret_cast<const char*>(base + str_ptr), len);
}

bool ShouldSkipIntroFile(PPCContext& __restrict ctx, uint8_t* base) {
  if (!REXCVAR_GET(skip_intro)) return false;
  const std::string_view path = ReadGuestObjectPath(ctx, base);
  if (!ContainsCaseInsensitive(path, "rb_cinematic.bik")) return false;

  if (ctx.r3.u32) {
    *reinterpret_cast<rex::be<uint32_t>*>(base + ctx.r3.u32) = 0xFFFFFFFFu;
  }
  if (ctx.r6.u32) {
    *reinterpret_cast<rex::be<uint32_t>*>(base + ctx.r6.u32) = 0xC0000034u;
    *reinterpret_cast<rex::be<uint32_t>*>(base + ctx.r6.u32 + 4u) = 0u;
  }
  ctx.r3.u64 = 0xC0000034u;  // STATUS_OBJECT_NAME_NOT_FOUND
  REXLOG_INFO("[SkipIntro] Skipped opening '{}'", path);
  return true;
}

bool IsDlcSongsDtaPath(std::string_view path) {
  return ContainsCaseInsensitive(path, "songs.dta");
}

void TryTrackOpenedFile(uint32_t handle_out_addr, uint8_t* base,
                        std::string_view path) {
  if (!handle_out_addr || path.empty()) return;
  const uint32_t handle =
      *reinterpret_cast<const rex::be<uint32_t>*>(base + handle_out_addr);
  if (handle == 0 || handle == 0xFFFFFFFFu) return;

  if (IsDlcSongsDtaPath(path)) {
    std::lock_guard<std::mutex> lock(g_dlc_io_mutex);
    g_songs_dta_handles.insert(handle);
    return;
  }

  if (!EndsWithCaseInsensitive(path, ".mogg")) {
    if (EndsWithCaseInsensitive(path, ".milo_xbox") || EndsWithCaseInsensitive(path, ".mid"))
      rb1::diag::Asset("scene_or_chart", path);
    return;
  }
  rb1::diag::Asset("audio", path);

  auto* ks = REX_KERNEL_STATE();
  auto xfile = ks ? ks->object_table()->LookupObject<rex::system::XFile>(handle)
                  : nullptr;
  if (!xfile || !xfile->file()) return;

  std::array<uint8_t, 20> prefix{};
  size_t nread = 0;
  if (xfile->file()->ReadSync(std::span<uint8_t>(prefix), 0, &nread) != 0 ||
      nread < 20) {
    return;
  }
  uint32_t ver = 0, ogg_offset = 0, num_chunks = 0;
  std::memcpy(&ver, prefix.data(), 4);
  std::memcpy(&ogg_offset, prefix.data() + 4, 4);
  std::memcpy(&num_chunks, prefix.data() + 16, 4);
  if (ver < 12u || ver > 16u) return;

  const size_t trailer_off = 20u + static_cast<size_t>(num_chunks) * 8u;
  if (ogg_offset < trailer_off + 72u || ogg_offset > 0x100000u) return;

  std::vector<uint8_t> head_buf(ogg_offset + 28u);
  nread = 0;
  if (xfile->file()->ReadSync(std::span<uint8_t>(head_buf), 0, &nread) != 0 ||
      nread < ogg_offset + 28u) {
    return;
  }

  const uint8_t* t = head_buf.data() + trailer_off;
  uint32_t magic_a = 0, magic_b = 0;
  uint64_t key_index = 0;
  std::memcpy(&magic_a, t + 16, 4);
  std::memcpy(&magic_b, t + 24, 4);
  std::memcpy(&key_index, t + 64, 8);

  std::array<uint8_t, 16> nonce{};
  std::memcpy(nonce.data(), t, 16);

  BCRYPT_ALG_HANDLE alg = GetAesEcbProvider();
  if (!alg) return;

  auto try_path = [&](bool x360_path, std::array<uint8_t, 16>& out_key,
                      BCRYPT_KEY_HANDLE& out_hk,
                      std::array<uint8_t, 28>& out_head28,
                      bool& out_hmxa) -> bool {
    out_key = DeriveMoggCtrKey(ver, magic_a, magic_b,
                               t + (x360_path ? 48 : 32), key_index, x360_path);
    BCRYPT_KEY_HANDLE hk = nullptr;
    if (BCryptGenerateSymmetricKey(alg, &hk, nullptr, 0,
                                   out_key.data(), 16, 0) != 0) {
      return false;
    }
    std::array<uint8_t, 28> test28{};
    std::memcpy(test28.data(), head_buf.data() + ogg_offset, 28);
    DecryptMoggCtrRange(hk, nonce, 0, test28.data(), 28);
    if (std::memcmp(test28.data(), "HMXA", 4) == 0) {
      std::memcpy(test28.data(), "OggS", 4);
      const uint32_t ha = MoggLcg(MoggLcg(magic_a ^ 0x5C5C5C5Cu));
      const uint32_t hb = MoggLcg(magic_b ^ 0x36363636u);
      test28[12] ^= static_cast<uint8_t>((ha >> 24) & 0xFFu);
      test28[13] ^= static_cast<uint8_t>((ha >> 16) & 0xFFu);
      test28[14] ^= static_cast<uint8_t>((ha >> 8) & 0xFFu);
      test28[15] ^= static_cast<uint8_t>(ha & 0xFFu);
      test28[20] ^= static_cast<uint8_t>((hb >> 24) & 0xFFu);
      test28[21] ^= static_cast<uint8_t>((hb >> 16) & 0xFFu);
      test28[22] ^= static_cast<uint8_t>((hb >> 8) & 0xFFu);
      test28[23] ^= static_cast<uint8_t>(hb & 0xFFu);
      out_hmxa = true;
      out_head28 = test28;
      out_hk = hk;
      return true;
    }
    if (std::memcmp(test28.data(), "OggS", 4) == 0) {
      out_hmxa = false;
      out_hk = hk;
      return true;
    }
    BCryptDestroyKey(hk);
    return false;
  };

  std::array<uint8_t, 16> ctr_key{};
  BCRYPT_KEY_HANDLE hk = nullptr;
  std::array<uint8_t, 28> head28{};
  bool is_hmxa = false;
  if (!try_path(false, ctr_key, hk, head28, is_hmxa) &&
      !try_path(true, ctr_key, hk, head28, is_hmxa)) {
    REXLOG_WARN("[DlcCompat] Failed to derive MOGG v{} key for '{}'", ver,
                path);
    return;
  }

  auto state = std::make_shared<MoggStreamState>();
  state->version = ver;
  state->ogg_offset = ogg_offset;
  state->nonce = nonce;
  state->key_handle = hk;
  state->has_head28_override = is_hmxa;
  state->head28 = head28;

  std::shared_ptr<MoggStreamState> old_state;
  {
    std::lock_guard<std::mutex> lock(g_dlc_io_mutex);
    auto it = g_mogg_handles.find(handle);
    if (it != g_mogg_handles.end()) {
      old_state = std::move(it->second);
    }
    g_mogg_handles[handle] = std::move(state);
  }
  if (old_state && old_state->key_handle) {
    BCryptDestroyKey(old_state->key_handle);
  }
  REXLOG_INFO("[DlcCompat] Decryption enabled for MOGG v{} '{}' (ogg_offset={:#x}, hmxa={})",
              ver, path, ogg_offset, is_hmxa);
}

void ProcessMoggRead(MoggStreamState& st, uint8_t* data, uint64_t read_offset,
                     uint32_t bytes_read) {
  if (!data || bytes_read == 0) return;
  if (read_offset == 0) {
    data[0] = 0x0Au;  // Present decrypted MOGG as v10 (unencrypted)
  }
  const uint64_t req_end = read_offset + bytes_read;
  const uint64_t pay_start = std::max<uint64_t>(read_offset, st.ogg_offset);
  if (pay_start < req_end) {
    std::lock_guard<std::mutex> lock(st.lock);
    const uint64_t pay_len = req_end - pay_start;
    uint8_t* dst = data + (pay_start - read_offset);
    DecryptMoggCtrRange(st.key_handle, st.nonce, pay_start - st.ogg_offset, dst,
                        static_cast<size_t>(pay_len));
    if (st.has_head28_override) {
      const uint64_t ov_end =
          std::min<uint64_t>(req_end, static_cast<uint64_t>(st.ogg_offset) + 28u);
      if (pay_start < ov_end) {
        const size_t dst_off = static_cast<size_t>(pay_start - read_offset);
        const size_t src_off = static_cast<size_t>(pay_start - st.ogg_offset);
        const size_t ov_len = static_cast<size_t>(ov_end - pay_start);
        std::memcpy(data + dst_off, st.head28.data() + src_off, ov_len);
      }
    }
  }
}

void PatchSongsDtaBuffer(char* buf, size_t len) {
  bool patched = false;
  auto blank_all = [&](std::string_view pat) {
    if (len < pat.size()) return;
    std::string_view view(buf, len);
    size_t pos = 0;
    while ((pos = view.find(pat, pos)) != std::string_view::npos) {
      std::memset(buf + pos, ' ', pat.size());
      pos += pat.size();
      patched = true;
    }
  };

  blank_all("(fake {== $SONG_VERSION 0})");
  blank_all("(format 3)");
  blank_all("(format 4)");
  blank_all("(version 2)");
  blank_all("(version 3)");
  blank_all("(version 4)");

  if (patched) {
    REXLOG_INFO("[DlcCompat] Patched RB2+ songs.dta metadata in memory");
  }
}
}  // namespace

REX_HOOK_RAW(__imp__NtCreateFile) {
  if (ShouldSkipIntroFile(ctx, base)) return;
  const uint32_t handle_out = ctx.r3.u32;
  const std::string_view path = ReadGuestObjectPath(ctx, base);
  static auto* orig = reinterpret_cast<PPCFunc*>(GetProcAddress(
      GetModuleHandleW(L"rexruntime.dll"), "__imp__NtCreateFile"));
  if (!orig) REX_FATAL("Missing original NtCreateFile");
  orig(ctx, base);
  if (ctx.r3.u32 == 0) {
    TryTrackOpenedFile(handle_out, base, path);
  }
}

REX_HOOK_RAW(__imp__NtOpenFile) {
  if (ShouldSkipIntroFile(ctx, base)) return;
  const uint32_t handle_out = ctx.r3.u32;
  const std::string_view path = ReadGuestObjectPath(ctx, base);
  static auto* orig = reinterpret_cast<PPCFunc*>(GetProcAddress(
      GetModuleHandleW(L"rexruntime.dll"), "__imp__NtOpenFile"));
  if (!orig) REX_FATAL("Missing original NtOpenFile");
  orig(ctx, base);
  if (ctx.r3.u32 == 0) {
    TryTrackOpenedFile(handle_out, base, path);
  }
}

REX_HOOK_RAW(__imp__NtReadFile) {
  const uint32_t file_handle = ctx.r3.u32;
  const uint32_t iosb_addr = ctx.r7.u32;
  const uint32_t buf_addr = ctx.r8.u32;
  const uint32_t buf_len = ctx.r9.u32;
  const uint32_t byte_offset_ptr = ctx.r10.u32;

  bool is_songs_dta = false;
  std::shared_ptr<MoggStreamState> mogg_state;
  {
    std::lock_guard<std::mutex> lock(g_dlc_io_mutex);
    is_songs_dta = g_songs_dta_handles.contains(file_handle);
    auto it = g_mogg_handles.find(file_handle);
    if (it != g_mogg_handles.end()) {
      mogg_state = it->second;
    }
  }

  uint64_t read_offset = 0;
  if (mogg_state) {
    bool have_explicit = false;
    if (byte_offset_ptr) {
      read_offset =
          *reinterpret_cast<const rex::be<uint64_t>*>(base + byte_offset_ptr);
      have_explicit = (read_offset != 0xFFFFFFFFFFFFFFFFULL);
    }
    if (!have_explicit) {
      auto* ks = REX_KERNEL_STATE();
      auto xfile =
          ks ? ks->object_table()->LookupObject<rex::system::XFile>(file_handle)
             : nullptr;
      read_offset = xfile ? xfile->position() : 0u;
    }
  }

  static auto* orig = reinterpret_cast<PPCFunc*>(GetProcAddress(
      GetModuleHandleW(L"rexruntime.dll"), "__imp__NtReadFile"));
  if (!orig) REX_FATAL("Missing original NtReadFile");
  orig(ctx, base);

  if ((is_songs_dta || mogg_state) &&
      (ctx.r3.u32 == 0 || ctx.r3.u32 == 0x103u) && buf_addr) {
    uint32_t bytes_read = buf_len;
    if (iosb_addr) {
      const uint32_t info =
          *reinterpret_cast<const rex::be<uint32_t>*>(base + iosb_addr + 4u);
      if (info <= bytes_read) bytes_read = info;
    }
    if (bytes_read > 0) {
      if (is_songs_dta) {
        PatchSongsDtaBuffer(reinterpret_cast<char*>(base + buf_addr),
                            bytes_read);
      }
      if (mogg_state) {
        ProcessMoggRead(*mogg_state, base + buf_addr, read_offset, bytes_read);
      }
    }
  }
}

REX_HOOK_RAW(__imp__NtReadFileScatter) {
  const uint32_t file_handle = ctx.r3.u32;
  bool is_mogg = false;
  {
    std::lock_guard<std::mutex> lock(g_dlc_io_mutex);
    is_mogg = g_mogg_handles.contains(file_handle);
  }
  static auto* orig = reinterpret_cast<PPCFunc*>(GetProcAddress(
      GetModuleHandleW(L"rexruntime.dll"), "__imp__NtReadFileScatter"));
  if (!orig) REX_FATAL("Missing original NtReadFileScatter");
  orig(ctx, base);
  if (is_mogg) {
    REXLOG_WARN("[DlcCompat] Unexpected NtReadFileScatter on encrypted MOGG handle {:#x}",
                file_handle);
  }
}

REX_HOOK_RAW(__imp__NtClose) {
  const uint32_t handle = ctx.r3.u32;
  std::shared_ptr<MoggStreamState> closing_mogg;
  {
    std::lock_guard<std::mutex> lock(g_dlc_io_mutex);
    g_songs_dta_handles.erase(handle);
    auto it = g_mogg_handles.find(handle);
    if (it != g_mogg_handles.end()) {
      closing_mogg = std::move(it->second);
      g_mogg_handles.erase(it);
    }
  }
  if (closing_mogg && closing_mogg->key_handle) {
    std::lock_guard<std::mutex> lock(closing_mogg->lock);
    BCryptDestroyKey(closing_mogg->key_handle);
    closing_mogg->key_handle = nullptr;
  }
  static auto* orig = reinterpret_cast<PPCFunc*>(GetProcAddress(
      GetModuleHandleW(L"rexruntime.dll"), "__imp__NtClose"));
  if (!orig) REX_FATAL("Missing original NtClose");
  orig(ctx, base);
}
