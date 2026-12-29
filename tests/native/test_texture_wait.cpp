#include <catch_amalgamated.hpp>

#include "native/texture_wait.h"

using topspin4::native::TextureWait;
using namespace std::chrono_literals;

TEST_CASE("A frame's waits for textures share one limit", "[texture_wait]") {
  TextureWait wait;
  CHECK(wait.Left() == TextureWait::kPerFrame);
  wait.Spend(3ms);
  wait.Spend(1ms);
  CHECK(wait.Left() == TextureWait::kPerFrame - 4ms);
}

TEST_CASE("A wait that overran leaves nothing, and the next frame starts afresh",
          "[texture_wait]") {
  TextureWait wait;
  wait.Spend(TextureWait::kPerFrame + 5ms);
  CHECK(wait.Left() == 0ns);
  wait.BeginFrame();
  CHECK(wait.Left() == TextureWait::kPerFrame);
}
