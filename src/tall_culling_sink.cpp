#include "tall_culling.h"

namespace topspin4::tall_culling {

namespace {
Sink g_sink{};
}

Sink& GetSink() { return g_sink; }

}  // namespace topspin4::tall_culling
