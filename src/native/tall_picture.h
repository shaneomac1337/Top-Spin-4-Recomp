// A 16:10 picture (ts4_aspect_ratio, the Graphics setting "Aspect ratio": Auto
// by default; 16:9 turns it off).
//
// The game draws 16:9 at 1280x720 and knows no other shape. On a window taller than 16:9 Native
// shows more of the scene above and below instead of black bars, up to 16:10, without changing
// the game's cameras or targets: every draw into the 1280x720 picture is scaled vertically in
// clip space by height_scale (0.9 at 16:10) and the presenter shows the finished frame at the
// window's shape, which undoes the squeeze. The middle 16:9 is the original picture, the HUD
// included, and what the game clipped above and below it is now on screen.
//
// Three kinds of draw differ:
//   - full-screen passes (sky, bloom, the scene's composite) write clip positions without a
//     projection and keep covering the whole target;
//   - 2D layers as tall as the 16:9 picture (menu backgrounds, fades) are scaled only as far as
//     they still cover it;
//   - movies are scaled as the rest, so they keep their 16:9 between black bars.
// The game culls against its own 16:9 frustum; tall_culling.h widens that by the same factor.

#pragma once

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <span>

#include "native/guest_decode.h"

namespace topspin4::native::tall_picture {

// How far a 16:9 picture is squeezed to fit the shape: the 16:9 height over the shown height.
constexpr float HeightScale(const guest::PictureShape& shape) {
  return float(uint64_t(shape.width) * 9) / float(uint64_t(shape.height) * 16);
}

// Swing's vertex shaders that place a quad in clip space with no view-projection (from the HLSL of
// the 245 shaders loaded by the main menu): 077a (bloom, blur and shadow passes) and 4d05 (sky
// and composite) are met in every match frame, d0d4 builds mip chains on a 1280x720 surface.
inline constexpr uint64_t kFullScreenVertexShaders[] = {
    0x077a19d9e3204985ull, 0x4d052006efdf273aull, 0xd0d48c7a140d62c6ull, 0x9d7d9f03c1801f8dull,
    0x5dcfcd32c43095e1ull, 0x4e6b2b118a028a2dull, 0xb16b7f3e6d87b369ull,
};
// The menus' and HUD's vertex shaders for images and boxes (text has its own, d5c60d82db4a5db7).
inline constexpr uint64_t kLayerVertexShaders[] = {0x07be2416b590cd18ull, 0x3466e30f4ab204f1ull};

inline bool Contains(std::span<const uint64_t> hashes, uint64_t hash) {
  return std::find(hashes.begin(), hashes.end(), hash) != hashes.end();
}

// Whether the viewport is the whole 1280x720 picture; shadow maps, bloom targets and the texts
// drawn into textures have others and stay as they are.
inline bool IsPictureViewport(float x_scale, float x_offset, float y_scale, float y_offset) {
  return std::abs(x_scale) == 640.0f && x_offset == 640.0f && std::abs(y_scale) == 360.0f &&
         y_offset == 360.0f;
}

// The clip-space y range of a 2D layer's vertices.
struct Extent {
  float min = 1e30f, max = -1e30f;
  // position: x, y, z. world and view_projection: the shader's matWorld (c177) and
  // matViewProjection (c181), rows of four floats, applied to a row vector.
  void Add(const float position[3], const float world[16], const float view_projection[16]) {
    float p[4], y = 0.0f, w = 0.0f;
    for (int i = 0; i < 4; ++i) {
      p[i] = position[0] * world[i] + position[1] * world[4 + i] + position[2] * world[8 + i] +
             world[12 + i];
    }
    for (int i = 0; i < 4; ++i) {
      y += p[i] * view_projection[i * 4 + 1];
      w += p[i] * view_projection[i * 4 + 3];
    }
    if (w <= 0.0f) return;
    min = std::min(min, y / w);
    max = std::max(max, y / w);
  }
};

// A 2D layer's own scale: height_scale, or less of a squeeze (up to none) for one that covers the
// 16:9 picture's height, so that it covers the taller one too.
inline float LayerScale(const Extent& extent, float height_scale) {
  const float reach = std::min(-extent.min, extent.max);
  if (reach < 0.995f) return height_scale;
  return std::max(height_scale, std::min(1.0f, 1.0f / reach));
}

// A scissor edge (guest rows, 0..720) moved with a draw scaled by scale; the picture's own top
// and bottom stay.
inline int32_t ScissorRow(int32_t row, float scale, bool bottom) {
  if (row <= 0 || row >= 720) return row;
  const float moved = 360.0f + (float(row) - 360.0f) * scale;
  return int32_t(bottom ? std::ceil(moved) : std::floor(moved));
}

}  // namespace topspin4::native::tall_picture
