// How long one frame may wait for textures still being read. A draw without its texture samples
// the transparent-black default: a player's clothes turned black for a single frame when Top Spin
// 4 brought in another texture for them. Waiting for every texture instead held the first frames
// of an intro, which bring in hundreds, up to 84 ms longer. So a frame waits up to the limit,
// enough for a player's textures, and draws the rest without. Pure.

#pragma once

#include <chrono>

namespace topspin4::native {

class TextureWait {
 public:
  using Duration = std::chrono::nanoseconds;
  static constexpr Duration kPerFrame = std::chrono::milliseconds(8);

  void BeginFrame() { left_ = kPerFrame; }
  Duration Left() const { return left_; }
  // A wait can take longer than it asked for.
  void Spend(Duration waited) { left_ = waited < left_ ? left_ - waited : Duration::zero(); }

 private:
  Duration left_ = kPerFrame;
};

}  // namespace topspin4::native
