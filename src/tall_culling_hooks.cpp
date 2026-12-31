// The 16:10 picture's culling hook (tall_culling.h), built into the Swing Module's DLL:
//   886f1800  the frustum planes from a view-projection (r3 the planes, r4 the matrix); a leaf
//             that uses no stack

#include <atomic>
#include <bit>
#include <cstdint>
#include <cstring>

#include <rex/hook.h>

#include "tall_culling.h"

DECLARE_REX_FUNC(sub_886F1800);

REX_HOOK_RAW(sub_886F1800) {
  const auto& sink = topspin4::tall_culling::GetSink();
  const float scale = sink.height_scale ? sink.height_scale() : 1.0f;
  if (scale >= 1.0f) {
    __imp__sub_886F1800(ctx, base);
    return;
  }
  static std::atomic<bool> logged{false};
  if (sink.log && !logged.exchange(true)) sink.log("tall picture: culling widened (886f1800)");
  // The copy goes below the caller's stack frame, free while a leaf without a frame runs.
  const uint32_t matrix = ctx.r4.u32;
  const uint32_t copy = (ctx.r1.u32 - 128) & ~15u;
  std::memcpy(base + copy, base + matrix, 64);
  for (uint32_t row = 0; row < 4; ++row) {
    uint8_t* y = base + copy + row * 16 + 4;
    uint32_t bits;
    std::memcpy(&bits, y, sizeof(bits));
    bits = __builtin_bswap32(std::bit_cast<uint32_t>(
        std::bit_cast<float>(__builtin_bswap32(bits)) * scale));
    std::memcpy(y, &bits, sizeof(bits));
  }
  ctx.r4.u64 = copy;
  __imp__sub_886F1800(ctx, base);
}
