// Created players' portraits, built into the Swing Module's DLL. The player creator renders each
// portrait (PCThumbnail*.dds in the save) into the "PlayerCreatorThumbnail" texture. The next
// frame its handler (88733968) converts that texture with the CPU into a new one, which the game
// compresses and saves. On the console the rendered pixels are in shared memory by then. Here
// they are on the host GPU, so the game saved an empty portrait and showed a blank one in
// Career. The hook has the renderer write the texture to guest memory first.

#include <cstdint>
#include <cstring>

#include <rex/hook.h>

#include "d3d/sink.h"

DECLARE_REX_FUNC(sub_88733968);

namespace {

constexpr uint32_t kRenderer = 0x88d45ad4;       // pointer to the renderer
constexpr uint32_t kThumbnailHash = 0x03e14ba0;  // CRC-32 of "PlayerCreatorThumbnail" (88608618)
constexpr uint32_t kFetchAddress = 32;  // in a texture object: its fetch constant's address word

uint32_t Load32(const uint8_t* base, uint32_t address) {
  uint32_t value;
  std::memcpy(&value, base + address, sizeof(value));
  return __builtin_bswap32(value);
}

// The game's render texture table: renderer+16 points at it. +4 and +8 bound its {name hash,
// index} pairs, +36 is its entries, 68 bytes each with the texture object at +8.
uint32_t FindThumbnail(const uint8_t* base) {
  const uint32_t renderer = Load32(base, kRenderer);
  const uint32_t table = renderer ? Load32(base, renderer + 16) : 0;
  if (!table) return 0;
  const uint32_t end = Load32(base, table + 8);
  for (uint32_t pair = Load32(base, table + 4); pair < end; pair += 8) {
    if (Load32(base, pair) != kThumbnailHash) continue;
    const int32_t index = int32_t(Load32(base, pair + 4));
    return index < 0 ? 0 : Load32(base, Load32(base, table + 36) + uint32_t(index) * 68 + 8);
  }
  return 0;
}

}  // namespace

REX_HOOK_RAW(sub_88733968) {
  const topspin4::d3d::Sink& sink = topspin4::d3d::GetSink();
  constexpr auto kSwing = topspin4::d3d::Module::kSwing;
  const uint32_t rendered = FindThumbnail(base);
  const uint32_t rendered_pixels = rendered ? Load32(base, rendered + kFetchAddress) : 0;
  if (rendered && sink.read_texture) sink.read_texture(kSwing, base, rendered);
  __imp__sub_88733968(ctx, base);
  // The handler returns early when no capture is running and leaves the texture in place.
  const uint32_t converted = FindThumbnail(base);
  if (converted && sink.texture_written &&
      (converted != rendered || Load32(base, converted + kFetchAddress) != rendered_pixels)) {
    sink.texture_written(kSwing, base, converted);
  }
}
