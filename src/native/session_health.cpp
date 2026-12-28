#include "native/session_health.h"

#include <algorithm>
#include <chrono>

#ifdef _WIN32
#ifndef NOMINMAX
#define NOMINMAX
#endif
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
// After windows.h.
#include <psapi.h>
#endif

#include <rex/cvar.h>
#include <rex/logging.h>

#include "native/write_watch.h"

REXCVAR_DEFINE_BOOL(ts4_session_health, true, "TopSpin4",
                    "Log a line every 30 s with what could slow a long session down (frame "
                    "pacing, page protection, cache sizes, memory, handles)");

namespace topspin4::native::session_health {

namespace {

using Clock = std::chrono::steady_clock;

constexpr double kPeriodSeconds = 30.0;
constexpr double kSlowFrameMs = 25.0;  // as the hitch lines
constexpr int kProbeRepeats = 5;

struct Usage {
  uint32_t thread_id = 0;
  double thread_cpu_ms = 0;
  double process_cpu_ms = 0;
  uint64_t handles = 0;
  uint64_t private_mb = 0;
  uint64_t working_set_mb = 0;
};

#ifdef _WIN32
double Ms(const FILETIME& time) {
  return double(uint64_t(time.dwHighDateTime) << 32 | time.dwLowDateTime) / 1e4;
}
#endif

Usage ReadUsage() {
  Usage usage;
#ifdef _WIN32
  FILETIME created, exited, kernel, user;
  usage.thread_id = GetCurrentThreadId();
  if (GetThreadTimes(GetCurrentThread(), &created, &exited, &kernel, &user)) {
    usage.thread_cpu_ms = Ms(kernel) + Ms(user);
  }
  if (GetProcessTimes(GetCurrentProcess(), &created, &exited, &kernel, &user)) {
    usage.process_cpu_ms = Ms(kernel) + Ms(user);
  }
  DWORD handles = 0;
  if (GetProcessHandleCount(GetCurrentProcess(), &handles)) {
    usage.handles = handles;
  }
  PROCESS_MEMORY_COUNTERS_EX memory = {};
  if (K32GetProcessMemoryInfo(GetCurrentProcess(),
                              reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&memory),
                              sizeof(memory))) {
    usage.private_mb = memory.PrivateUsage >> 20;
    usage.working_set_mb = memory.WorkingSetSize >> 20;
  }
#endif
  return usage;
}

double UsSince(Clock::time_point start) {
  return std::chrono::duration<double, std::micro>(Clock::now() - start).count();
}

// The best of a few runs of a fixed integer loop: rises when the CPU clock drops (heat, power
// limit), whatever the game does.
double CpuProbeUs() {
  double best = 1e9;
  volatile uint32_t sink = 0;
  for (int i = 0; i < kProbeRepeats; ++i) {
    const auto start = Clock::now();
    uint32_t value = 1;
    for (uint32_t n = 0; n < 100000; ++n) {
      value = value * 1664525u + 1013904223u;
      sink = value;
    }
    best = std::min(best, UsSince(start));
  }
  return best;
}

// Protecting and unprotecting one page of our own: the write watch's basic cost. Wine does it
// under a process-wide lock.
double ProtectProbeUs() {
#ifdef _WIN32
  static void* const page = VirtualAlloc(nullptr, 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
  if (!page) {
    return 0;
  }
  constexpr int kPairs = 20;
  const auto start = Clock::now();
  for (int i = 0; i < kPairs; ++i) {
    DWORD old;
    *static_cast<volatile uint8_t*>(page) = uint8_t(i);
    VirtualProtect(page, 4096, PAGE_READONLY, &old);
    VirtualProtect(page, 4096, PAGE_READWRITE, &old);
  }
  return UsSince(start) / kPairs;
#else
  return 0;
#endif
}

struct State {
  Clock::time_point session_start;
  Clock::time_point window_start;
  Usage usage;
  uint32_t frames = 0;
  uint32_t slow_frames = 0;
  double worst_ms = 0;
  uint64_t renderer_ns = 0;
  uint64_t fence_ns = 0;
  bool started = false;
} g;

}  // namespace

void Frame(double frame_ms, uint64_t renderer_ns, uint64_t fence_ns, Sizes (*sizes)()) {
  const auto now = Clock::now();
  if (!g.started) {
    g.started = true;
    g.session_start = g.window_start = now;
    g.usage = ReadUsage();
    return;
  }
  ++g.frames;
  g.slow_frames += frame_ms > kSlowFrameMs;
  g.worst_ms = std::max(g.worst_ms, frame_ms);
  g.renderer_ns += renderer_ns;
  g.fence_ns += fence_ns;
  const double seconds = std::chrono::duration<double>(now - g.window_start).count();
  if (seconds < kPeriodSeconds) {
    return;
  }
  const write_watch::Stats watch = write_watch::TakeStats();
  if (REXCVAR_GET(ts4_session_health)) {
    const Usage usage = ReadUsage();
    // -1: presents moved to another thread within the window, so there is no difference to take.
    const double thread_ms = usage.thread_id == g.usage.thread_id
                                 ? (usage.thread_cpu_ms - g.usage.thread_cpu_ms) / g.frames
                                 : -1.0;
    const Sizes size = sizes();
    REXLOG_INFO(
        "session health: {:.1f} min: {:.1f} fps, slow frames {}, worst {:.1f} ms; per frame: "
        "renderer {:.2f} ms (fence {:.2f}), render thread CPU {:.2f} ms, page watches {:.1f} "
        "({:.3f} ms), guest writes caught {:.1f}; process CPU {:.2f} cores; geometry {} + {} "
        "entries, generation {}; textures {}, resolve targets {}, samplers {}; handles {}, "
        "private {} MB, working set {} MB; probes: CPU {:.0f} us, page protect {:.2f} us",
        std::chrono::duration<double>(now - g.session_start).count() / 60, g.frames / seconds,
        g.slow_frames, g.worst_ms, g.renderer_ns / 1e6 / g.frames, g.fence_ns / 1e6 / g.frames,
        thread_ms, double(watch.watches) / g.frames, watch.watch_ns / 1e6 / g.frames,
        double(watch.writes) / g.frames,
        (usage.process_cpu_ms - g.usage.process_cpu_ms) / (seconds * 1000), size.vertex_entries,
        size.index_entries, size.geometry_generation, size.textures, size.resolve_targets,
        size.samplers, usage.handles, usage.private_mb, usage.working_set_mb, CpuProbeUs(),
        ProtectProbeUs());
    g.usage = usage;
  }
  g.window_start = now;
  g.frames = g.slow_frames = 0;
  g.worst_ms = 0;
  g.renderer_ns = g.fence_ns = 0;
}

}  // namespace topspin4::native::session_health
