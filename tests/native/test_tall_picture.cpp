// src/native/tall_picture.h: a 16:10 picture's scale, its 2D layers and its scissors.

#include <catch_amalgamated.hpp>

#include "native/image_quality.h"
#include "native/tall_picture.h"

using namespace topspin4::native;
using Catch::Approx;
using guest::PictureShape;
using guest::ShapeFor;

TEST_CASE("the picture follows a window between 16:9 and 16:10, only with the setting on") {
  CHECK(ShapeFor(false, 1920, 1200) == PictureShape{16, 9});
  CHECK(ShapeFor(true, 1920, 1200) == PictureShape{16, 10});
  CHECK(ShapeFor(true, 1280, 1024) == PictureShape{16, 10});   // 5:4 keeps bars
  CHECK(ShapeFor(true, 1920, 1080) == PictureShape{16, 9});
  CHECK(ShapeFor(true, 3440, 1440) == PictureShape{16, 9});
  CHECK(ShapeFor(true, 1920, 1140) == PictureShape{1920, 1140});
  CHECK(ShapeFor(true, 0, 0) == PictureShape{16, 9});
  CHECK(tall_picture::HeightScale({16, 9}) == 1.0f);
  CHECK(tall_picture::HeightScale({16, 10}) == Approx(0.9f));
}

TEST_CASE("a 16:10 picture's output fills a 16:10 window") {
  using namespace image_quality;
  const Settings tall = ParseSettings({.resolution_scale = "auto", .aspect_ratio = "auto"});
  Plan plan = MakePlan(tall, 1920, 1200, {});
  CHECK(plan.scale == 2);
  CHECK(plan.output.output_width == 1920);
  CHECK(plan.output.output_height == 1200);
  // Drawn at the game's own size on a Steam Deck; the presenter stretches it.
  plan = MakePlan(tall, 1280, 800, {});
  CHECK(plan.scale == 1);
  CHECK(plan.output.output_height == 720);
  CHECK(plan.shape == PictureShape{16, 10});
  // Set to 16:9: the game's own shape.
  plan = MakePlan(ParseSettings({.resolution_scale = "auto", .aspect_ratio = "16:9"}), 1920, 1200, {});
  CHECK(plan.output.output_height == 1080);
  CHECK(plan.shape == PictureShape{16, 9});
}

// Swing's menu camera and a menu layer's matrix, from a main menu frame's constants.
constexpr float kWorld[16] = {-0.6675f, 0, 0, 0, 0, 0.667f, 0, 0, 0, 0, 0.6675f, 0, 0, 0, 0, 1};
constexpr float kViewProjection[16] = {0.9723f, 0, 0,  0,  0, 0, -1,     -1,
                                       0,       0, 0, 0, 0, 0, 621.8f, 622.3f};

tall_picture::Extent LayerOf(float bottom, float top) {
  float view_projection[16];
  std::copy(std::begin(kViewProjection), std::end(kViewProjection), view_projection);
  view_projection[9] = 1.728f;
  tall_picture::Extent extent;
  for (float z : {bottom, top}) {
    const float position[3] = {-961.0f, 0.0f, z};
    extent.Add(position, kWorld, view_projection);
  }
  return extent;
}

TEST_CASE("a layer as tall as the 16:9 picture still covers a 16:10 one") {
  using tall_picture::LayerScale;
  CHECK(LayerOf(-540.0f, 540.0f).max == Approx(1.0f).margin(0.002));
  // A fade that covers 16:9 exactly is not squeezed.
  CHECK(LayerScale(LayerOf(-540.0f, 540.0f), 0.9f) == Approx(1.0f).margin(0.002));
  // One that reaches 5% past is squeezed as far as it still covers.
  CHECK(LayerScale(LayerOf(-673.0f, 567.0f), 0.9f) == Approx(1.0f / 1.05f).margin(0.002));
  // One that reaches far enough, and the HUD, get the picture's scale.
  CHECK(LayerScale(LayerOf(-673.0f, 673.0f), 0.9f) == 0.9f);
  CHECK(LayerScale(LayerOf(-100.0f, 100.0f), 0.9f) == 0.9f);
  CHECK(LayerScale(LayerOf(-673.0f, 300.0f), 0.9f) == 0.9f);
}

TEST_CASE("only the whole 1280x720 picture is scaled") {
  CHECK(tall_picture::IsPictureViewport(640, 640, -360, 360));
  CHECK_FALSE(tall_picture::IsPictureViewport(320, 320, -180, 180));
  CHECK_FALSE(tall_picture::IsPictureViewport(256, 768, -512, 512));
}

TEST_CASE("a scissor moves with its draw; the picture's own edges stay") {
  using tall_picture::ScissorRow;
  CHECK(ScissorRow(0, 0.9f, false) == 0);
  CHECK(ScissorRow(720, 0.9f, true) == 720);
  CHECK(ScissorRow(8192, 0.9f, true) == 8192);
  CHECK(ScissorRow(360, 0.9f, false) == 360);
  CHECK(ScissorRow(100, 0.9f, false) == 126);
  CHECK(ScissorRow(600, 0.9f, true) == 576);
}
