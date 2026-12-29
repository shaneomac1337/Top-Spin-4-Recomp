#include <catch_amalgamated.hpp>

#include "native/descriptor_slots.h"

using topspin4::native::DescriptorSlots;

TEST_CASE("The first descriptor slot is index 0 and is not mistaken for a full heap",
          "[descriptor_slots]") {
  DescriptorSlots slots(2);
  const auto first = slots.Allocate();
  REQUIRE(first.has_value());
  CHECK(*first == 0);
  CHECK(slots.Allocate() == 1u);
  CHECK_FALSE(slots.Allocate().has_value());
}

TEST_CASE("Freed descriptor slots are reused, but never the default at index 0",
          "[descriptor_slots]") {
  DescriptorSlots slots(3);
  for (int i = 0; i < 3; ++i) slots.Allocate();
  slots.Free(0);
  CHECK_FALSE(slots.Allocate().has_value());
  slots.Free(2);
  CHECK(slots.Allocate() == 2u);
}
