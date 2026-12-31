// The exe's side of the 16:10 picture's culling (tall_culling.h): fills the sink the hook calls.

#include <rex/logging.h>

#include "native/native_renderer.h"
#include "tall_culling.h"

namespace topspin4::tall_culling {

void InstallHost() {
  Sink& sink = GetSink();
  sink.height_scale = &native::PictureHeightScale;
  sink.log = [](const char* message) { REXLOG_INFO("{}", message); };
}

}  // namespace topspin4::tall_culling
