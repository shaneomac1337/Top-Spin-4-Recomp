#include <catch_amalgamated.hpp>

#include "file_reads.h"

using topspin4::file_reads::MustWait;

constexpr uint32_t kFile = 0x4686b80c;
constexpr uint32_t kOther = 0xbfc9fd7c;

TEST_CASE("A read waits while the reader still has the file's finished read", "[file_reads]") {
  CHECK(MustWait({.file = kFile, .reader_file = kFile, .finished = true, .on_reader = false}));
}

TEST_CASE("A read starts at once when the reader has let go of the file", "[file_reads]") {
  CHECK_FALSE(MustWait({.file = kFile, .reader_file = 0, .finished = true, .on_reader = false}));
  CHECK_FALSE(
      MustWait({.file = kFile, .reader_file = kOther, .finished = true, .on_reader = false}));
}

TEST_CASE("A read never waits for one still under way", "[file_reads]") {
  CHECK_FALSE(
      MustWait({.file = kFile, .reader_file = kFile, .finished = false, .on_reader = false}));
}

TEST_CASE("The reader never waits for itself", "[file_reads]") {
  CHECK_FALSE(MustWait({.file = kFile, .reader_file = kFile, .finished = true, .on_reader = true}));
}
