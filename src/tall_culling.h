// The game's culling for a 16:10 picture (ts4_aspect_ratio, src/native/tall_picture.h).
//
// Native shows more of the scene above and below the game's 16:9 picture. Swing culls objects
// against the frustum of its own camera, so players, props and stands would vanish as they left
// the 16:9 part. Swing builds the frustum's planes in one place, 886f1800 (r3 the six planes,
// r4 the view-projection, row vectors), called only by 88713ac0. The hook hands it a copy whose
// y column is scaled by height_scale, which moves the top and bottom planes out by as much as
// the picture grows.
//
// Built into the Swing Module's DLL (tall_culling_hooks.cpp); it reaches the exe through this
// sink, which lives in the D3D sink's shared library (d3d/sink.h).

#pragma once

#include "d3d/sink.h"

namespace topspin4::tall_culling {

struct Sink {
  // The picture's vertical scale (tall_picture::HeightScale): 1 for 16:9, 0.9 for 16:10.
  float (*height_scale)();
  // A line for the log: the hook's first use, so a run confirms the route.
  void (*log)(const char* message);
};

TS4_D3D_SINK_API Sink& GetSink();

// The exe fills the sink (tall_culling_host.cpp), before any guest code runs.
void InstallHost();

}  // namespace topspin4::tall_culling
