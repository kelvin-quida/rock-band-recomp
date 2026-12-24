// Rock Band (45410829, XDK 2.0.6274) - NativeXRenderer D3D entry points and device/object layouts.

#include "native_x_renderer_rb1.h"
#include "diagnostics.h"

#include <native_x_renderer/hooks.h>
#include <rex/hook.h>

#include <cstdint>
#include <cstring>
#include <intrin.h>

extern "C" {
void __imp__sub_8246BEA8(PPCContext& __restrict ctx, uint8_t* base);
void __imp__sub_82531D28(PPCContext& __restrict ctx, uint8_t* base);
}

// Harmonix's Milo engine clears the post-process RT (sub_8246D688) and the
// BeginTiling backbuffer (sub_8246DAB0 -> sub_8246BEA8) to a dark-blue debug
// sentinel color (0.0, 0.0, 0.3, 1.0 / 0xFF00004C) right before drawing opaque
// fullscreen quads. When async shader/pipeline compilation skips a fullscreen
// draw on startup or first encounter, that blue clear color flashes on screen.
// Replace those sentinel clears with opaque black so skipped draws never flash blue.
REX_HOOK_RAW(sub_8246BEA8) {
  if (ctx.r4.u32 != 0) {
    uint32_t r_be = 0, g_be = 0, b_be = 0;
    std::memcpy(&r_be, base + ctx.r4.u32 + 0, 4);
    std::memcpy(&g_be, base + ctx.r4.u32 + 4, 4);
    std::memcpy(&b_be, base + ctx.r4.u32 + 8, 4);
    uint32_t r_u = _byteswap_ulong(r_be);
    uint32_t g_u = _byteswap_ulong(g_be);
    uint32_t b_u = _byteswap_ulong(b_be);
    float r = 0.0f, g = 0.0f, b = 0.0f;
    std::memcpy(&r, &r_u, 4);
    std::memcpy(&g, &g_u, 4);
    std::memcpy(&b, &b_u, 4);
    if (r == 0.0f && g == 0.0f && b > 0.25f && b < 0.35f) {
      const uint32_t zero = 0;
      std::memcpy(base + ctx.r4.u32 + 8, &zero, 4);
    }
  }
  __imp__sub_8246BEA8(ctx, base);
}

REX_HOOK_RAW(sub_82531D28) {
  if (ctx.lr == 0x8246D894u && (ctx.r7.u32 & 0x00FFFF00u) == 0u &&
      (ctx.r7.u32 & 0xFFu) != 0u) {
    ctx.r7.u64 = ctx.r7.u32 & 0xFF000000u;
  }
  __imp__sub_82531D28(ctx, base);
}

// Draws
NATIVE_X_RENDERER_HOOK(82532BF8, DrawIndexedVertices)
NATIVE_X_RENDERER_HOOK(82532810, DrawVertices)
NATIVE_X_RENDERER_HOOK(82532288, DrawVerticesUP)
NATIVE_X_RENDERER_HOOK(82531DE8, BeginVertices)
NATIVE_X_RENDERER_HOOK(825322D0, BeginIndexedVertices)
NATIVE_X_RENDERER_HOOK(82532800, EndVertices)

// Render targets, clears, resolves, tiling
NATIVE_X_RENDERER_HOOK(8252BED0, SetRenderTarget)
NATIVE_X_RENDERER_HOOK(8252C238, SetDepthStencilSurface)
NATIVE_X_RENDERER_HOOK(82531C00, Clear)
NATIVE_X_RENDERER_HOOK(82531570, ClearF)
NATIVE_X_RENDERER_HOOK(8252CBE8, Resolve)
// Keep the renderer's Enter/original/Leave ordering. Only trace frame boundaries.
#define RB1_FRAME_HOOK(address, call)                                          \
  REX_EXTERN(__imp__sub_##address);                                           \
  REX_HOOK_RAW(sub_##address) {                                               \
    using namespace rb1::diag;                                                \
    Record(Op::call, ctx.r4.u32);                                             \
    if (native_x_renderer::detail::g_hooks_active) {                           \
      native_x_renderer::detail::Enter(native_x_renderer::Call::k##call, ctx, base); \
      __imp__sub_##address(ctx, base);                                         \
      native_x_renderer::detail::Leave(native_x_renderer::Call::k##call, ctx, base); \
    } else {                                                                  \
      __imp__sub_##address(ctx, base);                                         \
    }                                                                         \
    if constexpr (Op::call == Op::Present) Record(Op::Presented, 0);           \
  }
RB1_FRAME_HOOK(8253AF90, BeginTiling)
RB1_FRAME_HOOK(8253B428, EndTiling)
NATIVE_X_RENDERER_HOOK(8253AE20, SetPredication)
NATIVE_X_RENDERER_HOOK(8252BD98, SetViewport)
NATIVE_X_RENDERER_HOOK(8252B560, SetScissorRect)

// Shaders, vertex input, textures, constants
NATIVE_X_RENDERER_HOOK(82535188, SetVertexShader)
NATIVE_X_RENDERER_HOOK(82534ED0, SetPixelShader)
NATIVE_X_RENDERER_HOOK(82535358, SetVertexDeclaration)
NATIVE_X_RENDERER_HOOK(8252B660, SetStreamSource)
NATIVE_X_RENDERER_HOOK(8252B780, SetIndices)
NATIVE_X_RENDERER_HOOK(82528DC8, SetTexture)
NATIVE_X_RENDERER_HOOK(82534B40, SetVertexShaderConstantF)
NATIVE_X_RENDERER_HOOK(82534C28, SetPixelShaderConstantF)

// Resources
NATIVE_X_RENDERER_HOOK(82528A70, VertexBufferUnlock)
NATIVE_X_RENDERER_HOOK(82528A68, IndexBufferLock)
NATIVE_X_RENDERER_HOOK(82528A78, IndexBufferUnlock)
NATIVE_X_RENDERER_HOOK(82528CC8, TextureUnlock)
NATIVE_X_RENDERER_HOOK(82528390, TextureLock)
NATIVE_X_RENDERER_HOOK(825408C8, FlushCpuRange)

// Command buffer segments, GPR allocation, queries, frame
NATIVE_X_RENDERER_HOOK(8253D080, KickSegment)
NATIVE_X_RENDERER_HOOK(8253CA28, NewSegment)
NATIVE_X_RENDERER_HOOK(825354E8, SetShaderGPRAllocation)
NATIVE_X_RENDERER_HOOK(82526688, QueryIssue)
NATIVE_X_RENDERER_HOOK(82526870, QueryGetData)
RB1_FRAME_HOOK(8253A888, Present)
#undef RB1_FRAME_HOOK

namespace rb1 {

const native_x_renderer::Profile& NativeXRendererProfile() {
  static const native_x_renderer::Profile profile = [] {
    native_x_renderer::Profile p;
    p.game = "Rock Band (45410829)";
    p.xdk_version = "2.0.6274";
    p.output_width = 1280;
    p.output_height = 720;

    native_x_renderer::DeviceLayout& d = p.device;
    d.vs_constants_dirty = 0;
    d.ps_constants_dirty = 8;
    d.fetch_constants_dirty = 24;
    d.fetch_dirty_slot0_bit = 31;
    d.command_buffer_write = 48;
    d.fetch_constants = 1152;
    d.vs_float_constants = 1920;
    d.ps_float_constants = 6016;
    d.bool_loop_constants = 10112;
    d.register_groups = {{
        {10368, 0x2000, 16},
        {10444, 0x2100, 21},
        {10528, 0x2180, 5},
        {10548, 0x2200, 12},
        {10596, 0x2280, 21},
        {10680, 0x2300, 38},
        {10832, 0x2380, 8},
    }};
    d.fence_counter = 10908;
    d.write_back_block = 10896;
    d.flags = 10940;

    d.vertex_declaration = 11812;
    d.index_buffer = 12428;
    d.render_targets = 12432;
    d.depth_stencil = 12448;
    d.vertex_buffers = 12452;
    d.textures = 12536;
    d.viewport = 12640;
    d.pixel_shader = 12684;
    d.vertex_shader = 12688;
    d.predication_mask = 12700;
    d.tile_count = 12740;
    d.tile_rects = 12744;
    d.inline_draw_end = native_x_renderer::kUnknown;

    native_x_renderer::ObjectLayout& o = p.objects;
    o.texture_fetch = 28;
    o.surface_info = 28;
    o.surface_color_depth_info = 32;
    o.surface_size = 36;
    o.surface_width_minus_one = {18, 14};
    o.surface_height_minus_one = {3, 15};
    o.buffer_address = 24;
    o.buffer_size = 28;

    p.title_id = 0x45410829;
    p.texture_lock_level_arg = 2;
    return p;
  }();
  return profile;
}

}  // namespace rb1
