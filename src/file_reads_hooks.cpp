// The file read race's hooks (file_reads.h), built into the Swing Module's DLL:
//   88630fc8  starts an asynchronous read (r3 the file) and clears its "finished" flag
//   8888b030  the reader thread's loop; it never returns while the game runs

#include <atomic>
#include <chrono>
#include <cstdint>

#include <rex/hook.h>
#include <rex/thread.h>

#include "file_reads.h"

DECLARE_REX_FUNC(sub_88630FC8);
DECLARE_REX_FUNC(sub_8888B030);

namespace {

constexpr uint32_t kFileManager = 24;     // in a file: its manager
constexpr uint32_t kFileFinished = 580;   // in a file: the "finished" flag, a byte
constexpr uint32_t kReaderFile = 5348;    // in the manager: the file the reader is on

thread_local bool t_reader = false;

bool MustWait(const uint8_t* base, uint32_t file) {
  // Another thread's callback writes these, so read them afresh and in order: the flag is set
  // before anyone hears of the finished read.
  const auto* finished = reinterpret_cast<const volatile uint8_t*>(base + file + kFileFinished);
  const bool is_finished = *finished != 0;
  std::atomic_thread_fence(std::memory_order_acquire);
  return topspin4::file_reads::MustWait(
      {.file = file,
       .reader_file = REX_LOAD_U32(REX_LOAD_U32(file + kFileManager) + kReaderFile),
       .finished = is_finished,
       .on_reader = t_reader});
}

}  // namespace

REX_HOOK_RAW(sub_88630FC8) {
  // Microseconds as a rule: the reader is on its way out of its wait.
  while (MustWait(base, ctx.r3.u32)) {
    rex::thread::PreciseSleep(std::chrono::microseconds{50});
  }
  __imp__sub_88630FC8(ctx, base);
}

REX_HOOK_RAW(sub_8888B030) {
  t_reader = true;
  __imp__sub_8888B030(ctx, base);
  t_reader = false;
}
