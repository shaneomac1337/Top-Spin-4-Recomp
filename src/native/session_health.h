// One log line every 30 s with what could make a long session slow down: frame pacing, the
// render thread's CPU time, page-protection traffic, cache sizes, process resources and two
// fixed-cost probes. Lines from the start and the end of a session, compared, say which grew.
// On for everyone (--ts4_session_health): a player's log then shows it.

#pragma once

#include <cstdint>

namespace topspin4::native::session_health {

// Cache sizes, read only when a line is due.
struct Sizes {
  uint64_t vertex_entries = 0;
  uint64_t index_entries = 0;
  uint32_t geometry_generation = 0;
  uint64_t textures = 0;
  uint64_t resolve_targets = 0;
  uint64_t samplers = 0;
};

// Render thread, once a frame; sizes is called only when a line is due.
void Frame(double frame_ms, uint64_t renderer_ns, uint64_t fence_ns, Sizes (*sizes)());

}  // namespace topspin4::native::session_health
