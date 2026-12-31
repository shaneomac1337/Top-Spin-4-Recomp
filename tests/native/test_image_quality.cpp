// The image-quality plan (src/native/image_quality.h): what Native draws at for given image
// settings, window and device.

#include <catch_amalgamated.hpp>

#include <utility>
#include <vector>

#include "native/image_quality.h"
#include "settings/registry.h"

using namespace topspin4::native::image_quality;

namespace {

constexpr DeviceLimits kDesktop = {};

}  // namespace

TEST_CASE("the default settings give the original plan") {
  const Plan plan = MakePlan({}, 1280, 720, kDesktop);
  CHECK(plan.scale == 1);
  CHECK_FALSE(plan.clamped);
  CHECK(plan.output.output_width == 1280);
  CHECK(plan.output.output_height == 720);
  CHECK_FALSE(plan.output.downsample);
  CHECK(plan.lod_bias == 0.0f);
  CHECK(plan.texture_filtering == -1);
  CHECK_FALSE(plan.cas.enabled);
  CHECK(plan.SamplesFor(1) == 1);
  CHECK(plan.SamplesFor(2) == 2);
}

TEST_CASE("a Resolution scale draws every target at that multiple and fits the window") {
  Settings settings;
  settings.resolution_scale = 2;
  const Plan plan = MakePlan(settings, 1920, 1080, kDesktop);
  CHECK(plan.scale == 2);
  CHECK(plan.output.downsample);
  CHECK(plan.output.output_width == 1920);
  CHECK(plan.output.output_height == 1080);
}

TEST_CASE("a scale whose targets do not fit the device is clamped, and says so") {
  // Scale 3 needs 3840-wide targets; a device whose images stop at 2560 holds only 2x.
  Settings settings;
  settings.resolution_scale = 3;
  DeviceLimits small = kDesktop;
  small.max_image_size = 2560;
  const Plan clamped = MakePlan(settings, 3840, 2160, small);
  CHECK(clamped.scale == 2);
  CHECK(clamped.clamped);
  // Vulkan guarantees 4096, so the largest scale always fits a conforming device.
  DeviceLimits guaranteed = kDesktop;
  guaranteed.max_image_size = 4096;
  const Plan fits = MakePlan(settings, 3840, 2160, guaranteed);
  CHECK(fits.scale == 3);
  CHECK_FALSE(fits.clamped);
  settings.resolution_scale = 2;
  CHECK_FALSE(MakePlan(settings, 3840, 2160, small).clamped);
}

TEST_CASE("the Resolution scale stops at 3x, whatever the settings value or the window") {
  CHECK(kMaxResolutionScale == 3);
  Settings settings;
  // A value above the maximum (only a caller that skipped the parse can give one) is clamped.
  settings.resolution_scale = 4;
  CHECK(MakePlan(settings, 7680, 4320, kDesktop).scale == kMaxResolutionScale);
  settings.resolution_scale = kAutoScale;
  CHECK(MakePlan(settings, 7680, 4320, kDesktop).scale == kMaxResolutionScale);
}

// ADR-0001: the default look is the original's, in any window (owner decision 2026-10-28).
TEST_CASE("the default plan in a window larger than 720p is still the original") {
  const std::vector<std::pair<uint32_t, uint32_t>> windows = {
      {1920, 1080}, {2560, 1440}, {3840, 2160}, {3440, 1440}, {1366, 768}};
  for (const auto& [width, height] : windows) {
    CAPTURE(width, height);
    const Plan plan = MakePlan({}, width, height, kDesktop);
    CHECK(plan.scale == 1);
    CHECK_FALSE(plan.clamped);
    CHECK_FALSE(plan.output.downsample);
    CHECK(plan.output.output_width == 1280);
    CHECK(plan.output.output_height == 720);
    CHECK(plan.lod_bias == 0.0f);
    CHECK(plan.texture_filtering == -1);
    CHECK_FALSE(plan.cas.enabled);
    CHECK(plan.SamplesFor(1) == 1);
    CHECK(plan.SamplesFor(2) == 2);
  }
}

TEST_CASE("the texture sharpness bias is 0 when the frame is drawn at or above the window") {
  Settings settings;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).lod_bias == 0.0f);  // the original
  settings.resolution_scale = 2;
  CHECK(MakePlan(settings, 2560, 1440, kDesktop).lod_bias == 0.0f);  // equal size
  CHECK(MakePlan(settings, 1920, 1080, kDesktop).lod_bias == 0.0f);  // supersampled
  settings.resolution_scale = 3;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).lod_bias == 0.0f);
}

TEST_CASE("the texture sharpness bias is 0 at 1x, however much the presenter upscales") {
  Settings settings;  // Resolution scale 1x
  CHECK(MakePlan(settings, 2560, 1440, kDesktop).lod_bias == 0.0f);
  CHECK(MakePlan(settings, 7680, 4320, kDesktop).lod_bias == 0.0f);
  // Auto that lands on 1x (a 720p window, or before the window has a size) is 1x too.
  settings.resolution_scale = kAutoScale;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).lod_bias == 0.0f);
  CHECK(MakePlan(settings, 0, 0, kDesktop).lod_bias == 0.0f);
  // So is a scale the device clamped down to 1x.
  settings.resolution_scale = 3;
  DeviceLimits tiny = kDesktop;
  tiny.max_image_size = 1280;
  CHECK(MakePlan(settings, 3840, 2160, tiny).scale == 1);
  CHECK(MakePlan(settings, 3840, 2160, tiny).lod_bias == 0.0f);
}

TEST_CASE("above 1x, the texture sharpness bias sharpens by the presenter's upscale") {
  Settings settings;
  settings.resolution_scale = 2;
  // 1440p shown at 2160p: log2(1440 / 2160).
  CHECK(MakePlan(settings, 3840, 2160, kDesktop).lod_bias ==
        Catch::Approx(-0.585).margin(0.001));
  // 1440p shown at 4320p: log2(1/3).
  CHECK(MakePlan(settings, 7680, 4320, kDesktop).lod_bias ==
        Catch::Approx(-1.585).margin(0.001));
  // The window's 16:9 area counts, not its whole height.
  CHECK(MakePlan(settings, 1280, 2880, kDesktop).lod_bias == 0.0f);
  // Never sharper than the device allows.
  DeviceLimits device = kDesktop;
  device.max_lod_bias = 1.0f;
  CHECK(MakePlan(settings, 7680, 4320, device).lod_bias == -1.0f);
  // Before the window has a size, nothing is upscaled.
  CHECK(MakePlan(settings, 0, 0, kDesktop).lod_bias == 0.0f);
}

TEST_CASE("the plan carries the device's limit on a sampler's bias") {
  DeviceLimits device = kDesktop;
  device.max_lod_bias = 15.99f;
  CHECK(MakePlan({}, 1280, 720, device).max_lod_bias == 15.99f);
  device.max_lod_bias = 2.0f;
  CHECK(MakePlan({}, 1280, 720, device).max_lod_bias == 2.0f);
}

TEST_CASE("anisotropic filtering at Original leaves the game's own filtering") {
  CHECK(MakePlan({}, 1280, 720, kDesktop).texture_filtering == -1);
}

// The level is the plan's; the device clamp is ChooseSampler's (test_sampler_choice.cpp), the one
// place a sampler's anisotropy is decided.
TEST_CASE("a forced anisotropic filtering level is the plan's, in anisotropic_override's form") {
  Settings settings;
  settings.anisotropic_filtering = 16;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).texture_filtering == 5);
  settings.anisotropic_filtering = 4;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).texture_filtering == 3);
  settings.anisotropic_filtering = 8;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).texture_filtering == 4);
}

TEST_CASE("the anisotropic_override flag is a number, or it is not an override") {
  CHECK(ParseFilteringOverride("-1") == -1);
  CHECK(ParseFilteringOverride("5") == 5);
  CHECK(ParseFilteringOverride("0") == 0);
  CHECK_FALSE(ParseFilteringOverride("").has_value());  // no such flag
  CHECK_FALSE(ParseFilteringOverride("high").has_value());
  CHECK_FALSE(ParseFilteringOverride("5x").has_value());
}

TEST_CASE("both renderers follow a direct anisotropic_override over the setting") {
  // No override: the setting's level, or the game's own.
  CHECK(EffectiveFiltering(5, std::nullopt) == 5);
  CHECK(EffectiveFiltering(-1, std::nullopt) == -1);
  // The setting writes its own level into the flag, so the two agree.
  CHECK(EffectiveFiltering(5, 5) == 5);
  // A developer's override wins, whatever the setting says: forced, off, or the game's own.
  CHECK(EffectiveFiltering(-1, 5) == 5);
  CHECK(EffectiveFiltering(5, 3) == 3);
  CHECK(EffectiveFiltering(5, 0) == 0);
  CHECK(EffectiveFiltering(5, -1) == -1);
  // Native takes the override through the plan's field, so it reaches ChooseSampler unchanged.
  Settings settings;
  settings.anisotropic_filtering = 16;
  CHECK(EffectiveFiltering(MakePlan(settings, 1280, 720, kDesktop).texture_filtering, 3) == 3);
}

TEST_CASE("filtering is reported forced when the effective filtering is not the game's own") {
  CHECK_FALSE(FilteringForced(-1, -1));
  CHECK_FALSE(FilteringForced(-1, std::nullopt));
  CHECK(FilteringForced(5, std::nullopt));  // the setting alone
  CHECK(FilteringForced(-1, 5));            // the override alone
  CHECK(FilteringForced(-1, 0));            // 0 forces filtering off, which is not the game's own
  // An override of the game's own filtering beats a setting: nothing is forced on either renderer.
  CHECK_FALSE(FilteringForced(5, -1));
}

TEST_CASE("sharpening levels map to fixed CAS strengths, and Off leaves CAS off") {
  Settings settings;
  CHECK_FALSE(MakePlan(settings, 1280, 720, kDesktop).cas.enabled);
  settings.sharpening = Sharpening::kLow;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).cas.sharpness == 0.25);
  settings.sharpening = Sharpening::kMedium;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).cas.sharpness == 0.5);
  settings.sharpening = Sharpening::kHigh;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).cas.sharpness == 0.8);
}

TEST_CASE("a --present_effect of cas sharpens, and bilinear does not") {
  CHECK(PresentEffectSharpens("cas"));
  CHECK_FALSE(PresentEffectSharpens("bilinear"));
  CHECK_FALSE(PresentEffectSharpens(""));
}

TEST_CASE("ts4_sharpening reaches the presenter only under the default present effect") {
  CHECK(SharpeningApplies("bilinear"));
  CHECK_FALSE(SharpeningApplies("cas"));
  CHECK_FALSE(SharpeningApplies("fsr"));
  CHECK_FALSE(SharpeningApplies(""));
}

TEST_CASE("a level reads as Nx, and none as its word") {
  CHECK(LevelText(2, "original") == "2x");
  CHECK(LevelText(16, "original") == "16x");
  CHECK(LevelText(0, "original") == "original");
  CHECK(LevelText(kAutoScale, "auto") == "auto");
}

TEST_CASE("a render target is scaled unless it is pinned to 1x") {
  const TargetShape main_scene = {1280, 720, false};
  const TargetShape shadow_map = {1040, 1024, true};
  // No target is pinned today.
  CHECK(kPinnedTargets.empty());
  CHECK(TargetScale(3, main_scene) == 3);
  CHECK(TargetScale(2, shadow_map) == 2);
  // A pinned one stays at 1x whatever the scale, and the others still scale.
  const TargetShape pinned[] = {shadow_map};
  CHECK(TargetScale(3, shadow_map, pinned) == 1);
  CHECK(TargetScale(3, main_scene, pinned) == 3);
  // The pin names the kind too: a colour target of that size is not the depth one.
  CHECK(TargetScale(3, {1040, 1024, false}, pinned) == 3);
}

TEST_CASE("the settings' values parse, and a value they do not allow is the default") {
  const Settings parsed = ParseSettings({.anisotropic_filtering = "16", .sharpening = "high"});
  CHECK(parsed.anisotropic_filtering == 16);
  CHECK(parsed.sharpening == Sharpening::kHigh);
  const Settings typo = ParseSettings({.anisotropic_filtering = "15", .sharpening = "hgih"});
  CHECK(typo.anisotropic_filtering == 0);
  CHECK(typo.sharpening == Sharpening::kOff);
  CHECK(ParseSettings({.anisotropic_filtering = "original", .sharpening = "off"}).anisotropic_filtering == 0);
}

TEST_CASE("the settings whose value is not allowed are named, so the log can say they are ignored") {
  CHECK(IgnoredSettings({}).empty());
  CHECK(IgnoredSettings({.resolution_scale = "auto", .msaa = "8", .anisotropic_filtering = "16",
                         .sharpening = "low"})
            .empty());
  CHECK(IgnoredSettings({.msaa = "2"}) == std::vector<std::string_view>{"ts4_msaa"});
  CHECK(IgnoredSettings({.resolution_scale = "5", .sharpening = "hgih"}) ==
        std::vector<std::string_view>{"ts4_resolution_scale", "ts4_sharpening"});
  // 4x is no longer a choice: a --ts4_resolution_scale=4 is ignored like any other typo.
  CHECK(IgnoredSettings({.resolution_scale = "4"}) ==
        std::vector<std::string_view>{"ts4_resolution_scale"});
  CHECK(IgnoredSettings({.anisotropic_filtering = "2"}) ==
        std::vector<std::string_view>{"ts4_anisotropic_filtering"});
}

TEST_CASE("the Resolution scale parses, and an invalid one is 1x") {
  CHECK(ParseSettings({.resolution_scale = "3"}).resolution_scale == 3);
  CHECK(ParseSettings({.resolution_scale = "1"}).resolution_scale == 1);
  CHECK(ParseSettings({.resolution_scale = "4"}).resolution_scale == 1);
  CHECK(ParseSettings({.resolution_scale = "5"}).resolution_scale == 1);
  CHECK(ParseSettings({.resolution_scale = "22"}).resolution_scale == 1);
}

TEST_CASE("texel offsets into a resolved texture are measured in guest texels") {
  // A resolve target drawn at 2x is 2x the guest size: a one-texel offset spans two.
  CHECK(TextureOffsetScale(2, true) == 2);
  // A texture the game loaded from memory is its guest size at any scale.
  CHECK(TextureOffsetScale(1, false) == 1);
  CHECK(TextureOffsetScale(3, false) == 1);
  // 4x, the most the descriptor index's two bits carry (XR_OFFSET_SCALE).
  CHECK(TextureOffsetScale(4, true) == 4);
  // A resolve target made before a scale change keeps its own scale.
  CHECK(TextureOffsetScale(3, true) == 3);
  // At 1x, offsets are as before.
  CHECK(TextureOffsetScale(1, true) == 1);
}

TEST_CASE("MSAA raises only the targets the game multisamples") {
  Settings settings;
  settings.msaa = 4;
  const Plan plan = MakePlan(settings, 1280, 720, kDesktop);
  CHECK(plan.SamplesFor(2) == 4);  // the match pass
  CHECK(plan.SamplesFor(1) == 1);  // everything else stays single-sampled
  settings.msaa = 8;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).SamplesFor(2) == 8);
  CHECK(MakePlan(settings, 1280, 720, kDesktop).SamplesFor(1) == 1);
}

TEST_CASE("an MSAA count the device lacks falls back to the highest it has below it") {
  Settings settings;
  settings.msaa = 8;
  DeviceLimits no_eight = kDesktop;
  no_eight.sample_counts = 1 | 2 | 4;
  CHECK(MakePlan(settings, 1280, 720, no_eight).SamplesFor(2) == 4);
  DeviceLimits required_only = kDesktop;
  required_only.sample_counts = 1 | 4;  // what Vulkan guarantees
  CHECK(MakePlan({}, 1280, 720, required_only).SamplesFor(2) == 1);
  CHECK(MakePlan(settings, 1280, 720, required_only).SamplesFor(2) == 4);
}

TEST_CASE("the samples asked for are the setting's or the game's, before the device's limit") {
  // Original on a device without 2x: the game's 2x was asked for and 1x given, a fallback the
  // renderer reports as it does a setting's.
  DeviceLimits required_only = kDesktop;
  required_only.sample_counts = 1 | 4;
  const Plan original = MakePlan({}, 1280, 720, required_only);
  CHECK(original.AskedSamples(2) == 2);
  CHECK(original.SamplesFor(2) < original.AskedSamples(2));
  CHECK(original.AskedSamples(1) == 1);
  Settings settings;
  settings.msaa = 8;
  DeviceLimits no_eight = kDesktop;
  no_eight.sample_counts = 1 | 2 | 4;
  const Plan eight = MakePlan(settings, 1280, 720, no_eight);
  CHECK(eight.AskedSamples(2) == 8);
  CHECK(eight.AskedSamples(1) == 1);  // a single-sampled target is never raised
  CHECK(eight.SamplesFor(2) == 4);
}

TEST_CASE("a target's sample counts are those it can be both drawn to and sampled at") {
  // Render targets are colour or depth-stencil attachments and are also sampled (resolves).
  constexpr uint32_t kAll = 1 | 2 | 4 | 8;
  TargetSampleLimits limits = {.framebuffer_color = kAll, .framebuffer_depth = kAll,
                               .framebuffer_stencil = kAll, .sampled_color = kAll,
                               .sampled_depth = kAll, .sampled_stencil = kAll};
  CHECK(TargetSampleCounts(limits) == kAll);
  // A device that draws at 8x but samples colour only at up to 4x: 8x falls back to 4x.
  TargetSampleLimits sampled_four = limits;
  sampled_four.sampled_color = 1 | 2 | 4;
  Settings settings;
  settings.msaa = 8;
  DeviceLimits device = kDesktop;
  device.sample_counts = TargetSampleCounts(sampled_four);
  CHECK(MakePlan(settings, 1280, 720, device).SamplesFor(2) == 4);
  TargetSampleLimits stencil_four = limits;
  stencil_four.sampled_stencil = 1 | 4;
  CHECK(TargetSampleCounts(stencil_four) == (1 | 4));
  TargetSampleLimits depth_four = limits;
  depth_four.sampled_depth = 1 | 2 | 4;
  CHECK(TargetSampleCounts(depth_four) == (1 | 2 | 4));
}

TEST_CASE("the debug sample cap drops every count above it") {
  constexpr uint32_t kAll = 1 | 2 | 4 | 8;
  TargetSampleLimits limits = {.framebuffer_color = kAll, .framebuffer_depth = kAll,
                               .framebuffer_stencil = kAll, .sampled_color = kAll,
                               .sampled_depth = kAll, .sampled_stencil = kAll};
  limits.debug_max_samples = 4;
  CHECK(TargetSampleCounts(limits) == (1 | 2 | 4));
  limits.debug_max_samples = 2;
  CHECK(TargetSampleCounts(limits) == (1 | 2));
  limits.debug_max_samples = 0;  // the device's own
  CHECK(TargetSampleCounts(limits) == kAll);
  limits.debug_max_samples = 1;
  CHECK(TargetSampleCounts(limits) == 1);
}

TEST_CASE("the MSAA setting parses, and an invalid one is Original") {
  CHECK(ParseSettings({.msaa = "4"}).msaa == 4);
  CHECK(ParseSettings({.msaa = "8"}).msaa == 8);
  CHECK(ParseSettings({.msaa = "original"}).msaa == 0);
  CHECK(ParseSettings({.msaa = "2"}).msaa == 0);
}

TEST_CASE("Auto picks the smallest multiple of 1280x720 that covers the window's 16:9 area") {
  Settings settings;
  settings.resolution_scale = kAutoScale;
  CHECK(MakePlan(settings, 1280, 720, kDesktop).scale == 1);
  CHECK(MakePlan(settings, 1920, 1080, kDesktop).scale == 2);
  CHECK(MakePlan(settings, 2560, 1440, kDesktop).scale == 2);
  CHECK(MakePlan(settings, 3840, 2160, kDesktop).scale == 3);
  CHECK(MakePlan(settings, 5120, 2880, kDesktop).scale == 3);  // capped at 3x
  // The frame is shown in the window's 16:9 area, so the bars beside or above it don't count.
  CHECK(MakePlan(settings, 3440, 1440, kDesktop).scale == 2);  // ultrawide: 2560x1440 shown
  CHECK(MakePlan(settings, 2560, 1600, kDesktop).scale == 2);  // 16:10: 2560x1440 shown
  CHECK(MakePlan(settings, 2564, 1421, kDesktop).scale == 2);  // a capped window: ~2526x1421
  CHECK(MakePlan(settings, 1280, 1024, kDesktop).scale == 1);  // 5:4: 1280x720 shown
  // Capped at 3, then clamped to the device.
  CHECK(MakePlan(settings, 7680, 4320, kDesktop).scale == 3);
  CHECK_FALSE(MakePlan(settings, 7680, 4320, kDesktop).clamped);
  DeviceLimits small = kDesktop;
  small.max_image_size = 2560;
  const Plan clamped = MakePlan(settings, 7680, 4320, small);
  CHECK(clamped.scale == 2);
  CHECK(clamped.clamped);
}

TEST_CASE("Auto follows the window: a resize gives the new window's scale") {
  Settings settings;
  settings.resolution_scale = kAutoScale;
  CHECK(MakePlan(settings, 1600, 900, kDesktop).scale == 2);
  CHECK(MakePlan(settings, 3840, 2160, kDesktop).scale == 3);
  CHECK(MakePlan(settings, 1280, 720, kDesktop).scale == 1);
}

TEST_CASE("Auto on a small window, or before the window has a size, stays at 1x") {
  Settings settings;
  settings.resolution_scale = kAutoScale;
  CHECK(MakePlan(settings, 960, 540, kDesktop).scale == 1);
  CHECK(MakePlan(settings, 0, 0, kDesktop).scale == 1);
  CHECK_FALSE(MakePlan(settings, 960, 540, kDesktop).clamped);
}

TEST_CASE("Auto parses") {
  CHECK(ParseSettings({.resolution_scale = "auto"}).resolution_scale == kAutoScale);
}

TEST_CASE("the values the plan allows are the settings registry's") {
  using topspin4::settings::FindSetting;
  const auto choices = [](std::string_view key) {
    const topspin4::settings::Setting* setting = FindSetting(key);
    REQUIRE(setting);
    return setting->choices;
  };
  const auto list = [](std::span<const std::string_view> values) {
    return std::vector<std::string_view>(values.begin(), values.end());
  };
  CHECK(list(kResolutionScaleChoices) == choices("ts4_resolution_scale"));
  CHECK(list(kMsaaChoices) == choices("ts4_msaa"));
  CHECK(list(kAnisotropicFilteringChoices) == choices("ts4_anisotropic_filtering"));
  CHECK(list(kSharpeningChoices) == choices("ts4_sharpening"));
  CHECK(list(kAspectRatioChoices) == choices("ts4_aspect_ratio"));
}

TEST_CASE("the plan's settings table is the registry's: names, values and renderers") {
  using topspin4::settings::kRendererClassic;
  using topspin4::settings::kRendererNative;
  using topspin4::settings::FindSetting;
  for (const SettingInfo& info : kSettings) {
    CAPTURE(info.name);
    const topspin4::settings::Setting* setting = FindSetting(info.name);
    REQUIRE(setting);
    CHECK(std::vector<std::string_view>(info.choices.begin(), info.choices.end()) ==
          setting->choices);
    CHECK(setting->AvailableOn(kRendererNative));
    CHECK(setting->AvailableOn(kRendererClassic) == !info.native_only);
  }
}
