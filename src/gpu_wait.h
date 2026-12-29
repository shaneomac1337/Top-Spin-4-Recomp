// The guest's wait for the GPU. Both copies of Direct3D 9 poll the GPU's progress in a loop, once
// or more per frame, and pace it with db16cyc (a Xenon hint that idles the hardware thread), which
// ReXGlue drops. The loop then kept one CPU core fully busy for most of every frame: heat and power
// a handheld needs for its GPU. The hook (gpu_wait_hooks.cpp) sleeps between polls instead.

#pragma once

#include <chrono>
#include <cstdint>
#include <optional>

namespace topspin4::gpu_wait {

using Clock = std::chrono::steady_clock;

// Decides what one poll does before it looks at the GPU: a short wait only pauses, so it ends as
// soon as it did before; a longer one sleeps.
class PollPacer {
 public:
  // Waits shorter than this never sleep.
  static constexpr std::chrono::microseconds kSpinFor{50};
  // The most a sleep can add to a wait, plus the timer's own lateness.
  static constexpr std::chrono::microseconds kSleep{200};

  // How long to sleep before this poll; zero to pause the CPU briefly instead. `wait` is the guest
  // time the wait began, which tells one wait from the next.
  std::chrono::microseconds BeforePoll(uint32_t wait, Clock::time_point now) {
    if (wait_ != wait) {
      wait_ = wait;
      first_poll_ = now;
    }
    return now - first_poll_ < kSpinFor ? std::chrono::microseconds{0} : kSleep;
  }

 private:
  std::optional<uint32_t> wait_;
  Clock::time_point first_poll_{};
};

}  // namespace topspin4::gpu_wait
