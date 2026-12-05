// rockband1 - ReXGlue Recompiled Project

#include "generated/default/rockband1_init.h"
#include "rockband1_app.h"

REXCVAR_DEFINE_BOOL(achievement_popups, false, "UI", "Show optional achievement popups (continuous overlay rendering)")
    .lifecycle(rex::cvar::Lifecycle::kInitOnly);

REX_DEFINE_APP(rockband1, Rockband1App::Create)
