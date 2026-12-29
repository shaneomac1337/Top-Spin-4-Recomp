#include <catch_amalgamated.hpp>

#include "gpu_wait.h"

using topspin4::gpu_wait::Clock;
using topspin4::gpu_wait::PollPacer;
using namespace std::chrono_literals;

TEST_CASE("A short GPU wait never sleeps", "[gpu_wait]") {
  PollPacer pacer;
  const auto start = Clock::time_point{} + 1h;
  for (auto waited = 0us; waited < PollPacer::kSpinFor; waited += 5us) {
    CHECK(pacer.BeforePoll(1, start + waited) == 0us);
  }
}

TEST_CASE("A long GPU wait sleeps before every poll until it ends", "[gpu_wait]") {
  PollPacer pacer;
  auto now = Clock::time_point{} + 1h;
  REQUIRE(pacer.BeforePoll(1, now) == 0us);
  // Some loops poll only once per 10,000 rounds, so polls can be far apart.
  for (const auto gap : {50us, 1us, 30us, 3000us}) {
    now += gap;
    CHECK(pacer.BeforePoll(1, now) == PollPacer::kSleep);
  }
}

TEST_CASE("A GPU wait right after a long one starts without sleeping", "[gpu_wait]") {
  PollPacer pacer;
  auto now = Clock::time_point{} + 1h;
  pacer.BeforePoll(1, now);
  now += 60us;
  REQUIRE(pacer.BeforePoll(1, now) == PollPacer::kSleep);
  now += 1us;
  CHECK(pacer.BeforePoll(2, now) == 0us);
}
