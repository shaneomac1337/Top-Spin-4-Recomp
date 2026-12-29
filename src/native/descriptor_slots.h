// The slots of one bindless descriptor heap. The first one handed out is index 0, which every
// draw samples whose texture is missing or still loading: textures.cpp puts the default resource
// there. A full heap is therefore an empty result, not index 0.

#pragma once

#include <cstdint>
#include <optional>
#include <vector>

namespace topspin4::native {

class DescriptorSlots {
 public:
  explicit DescriptorSlots(uint32_t capacity) : capacity_(capacity) {}

  // Freed slots are reused. Empty when the heap is full.
  std::optional<uint32_t> Allocate() {
    if (!free_.empty()) {
      const uint32_t index = free_.back();
      free_.pop_back();
      return index;
    }
    if (next_ >= capacity_) return std::nullopt;
    return next_++;
  }

  // Index 0 keeps its default: a view that got no slot of its own carries it too.
  void Free(uint32_t index) {
    if (index) free_.push_back(index);
  }

 private:
  uint32_t capacity_;
  uint32_t next_ = 0;
  std::vector<uint32_t> free_;
};

}  // namespace topspin4::native
