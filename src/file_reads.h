// A race in the game's file reads. The game's reader thread (PamReadThread_) issues a read, then
// sleeps until the file's "finished" flag is set, which the read's completion callback does on the
// same thread. The callback also tells the thread that asked for the data, and that thread may
// start the file's next read at once, which clears the flag again. When it got there before the
// reader looked at the flag, the reader slept forever: every later file read queued up behind it,
// and the game waited about a second for each animation it could not load, so it ran at one frame
// every few seconds until it was closed. The hook (file_reads_hooks.cpp) holds a new read back
// until the reader has let go of the file's previous one.

#pragma once

#include <cstdint>

namespace topspin4::file_reads {

// What a new read finds before it starts.
struct Handoff {
  uint32_t file;         // the file it reads
  uint32_t reader_file;  // the file the reader thread is on, 0 for none
  bool finished;         // the file's "finished" flag
  bool on_reader;        // it starts on the reader thread itself, from a completion callback
};

// Whether starting the read now would clear a flag the reader has yet to see. A read the reader
// thread starts itself can't wait for that thread; the callback sets the flag again after it.
constexpr bool MustWait(const Handoff& handoff) {
  return !handoff.on_reader && handoff.finished && handoff.reader_file == handoff.file;
}

}  // namespace topspin4::file_reads
