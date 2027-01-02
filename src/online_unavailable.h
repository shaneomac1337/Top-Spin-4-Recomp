// Online menus with no Xbox LIVE (ticket 15). Xbox LIVE on the main menu, the way to Player Match
// and World Tour, asks through a system message box: "This option is only available with an
// Xbox LIVE-enabled gamer profile or as a guest. Do you want to sign-in ?" [YES | NO]. YES opens
// the sign-in UI (Swing 0x888C6928), which can never sign in to a LIVE that is gone. This box
// says so instead, with one OK, and the game gets NO: it returns to the main menu and never opens
// the sign-in UI.
// The prompt is recognised by how it starts in each of the game's languages (ts4_language). If one
// is missed, the original prompt shows, and YES still returns to the menu
// (signin_ui_closes_unchanged).

#pragma once

#include <cstdint>
#include <optional>
#include <string_view>

#include <rex/kernel/xam/message_box.h>

namespace topspin4::online {

// How the prompt starts, and what shows instead, in the same language.
struct Prompt {
  std::string_view start, unavailable;
};
inline constexpr Prompt kPrompts[] = {
    // English
    {"This option is only available with an Xbox LIVE-enabled gamer profile",
     "Online features are not available yet. They are planned for future versions."},
    // German
    {"Dieser Spielmodus ist nur mit einem Xbox LIVE-aktivierten Spielerprofil",
     "Die Online-Funktionen sind noch nicht verf\xC3\xBCgbar. Sie sind f\xC3\xBCr sp\xC3\xA4tere Versionen geplant."},
    // French
    {"Cette option est disponible uniquement si le joueur est connect\xC3\xA9",
     "Les fonctions en ligne ne sont pas encore disponibles. Elles sont pr\xC3\xA9vues pour de futures versions."},
    // Spanish
    {"Esta opci\xC3\xB3n solo est\xC3\xA1 disponible con un perfil de jugador con Xbox LIVE",
     "Las funciones en l\xC3\xADnea a\xC3\xBAn no est\xC3\xA1n disponibles. Est\xC3\xA1n previstas para futuras versiones."},
    // Italian
    {"Questa opzione \xC3\xA8 disponibile solo con un profilo giocatore abilitato a Xbox LIVE",
     "Le funzioni online non sono ancora disponibili. Sono previste per le prossime versioni."},
};
inline constexpr uint32_t kAnswerNo = 1;  // the prompt's buttons are YES, NO

// The game's Xbox LIVE prompt becomes the unavailable message, answered NO; any other box
// is left alone.
inline std::optional<uint32_t> RewriteLivePrompt(rex::kernel::xam::TitleMessageBox& box) {
  if (box.buttons.size() != 2) return std::nullopt;
  for (const Prompt& prompt : kPrompts) {
    if (!box.text.starts_with(prompt.start)) continue;
    box.text = std::string(prompt.unavailable);
    box.buttons = {"OK"};
    box.active_button = 0;
    return kAnswerNo;
  }
  return std::nullopt;
}

}  // namespace topspin4::online
