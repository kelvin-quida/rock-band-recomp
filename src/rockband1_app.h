// rockband1 - ReXGlue Recompiled Project

#pragma once

#include <cstdlib>
#include <filesystem>
#include <fstream>
#include <rex/cvar.h>
#include <rex/filesystem.h>
#include <rex/rex_app.h>
#include <rex/ui/overlay/achievement_notification.h>
#include <rex/ui/window.h>

#include <native_x_renderer/native_x_renderer.h>
#include "native_x_renderer_rb1.h"
#include "diagnostics.h"

REXCVAR_DEFINE_BOOL(crash_diagnostics, true, "Diagnostics", "Record memory samples and crash stacks in logs/")
    .lifecycle(rex::cvar::Lifecycle::kInitOnly);
REXCVAR_DECLARE(bool, native_x_renderer);
REXCVAR_DECLARE(double, native_x_renderer_resolution_scale);

REXCVAR_DEFINE_STRING(dump_image, "", "Diagnostics", "Dump decrypted guest PE image to path and exit")
    .lifecycle(rex::cvar::Lifecycle::kInitOnly);

REXCVAR_DECLARE(std::string, game_data_root);
REXCVAR_DECLARE(std::string, user_data_root);
REXCVAR_DECLARE(std::string, cache_root);
REXCVAR_DECLARE(std::string, update_data_root);
REXCVAR_DECLARE(std::string, metadata_root);
REXCVAR_DECLARE(bool, achievement_popups);

class Rockband1App : public rex::ReXApp {
public:
  using rex::ReXApp::ReXApp;

  std::unique_ptr<rex::ui::AchievementNotificationDialog>
  CreateAchievementNotificationDialog() override {
    if (!REXCVAR_GET(achievement_popups))
      return nullptr;
    return rex::ReXApp::CreateAchievementNotificationDialog();
  }

  static std::unique_ptr<rex::ui::WindowedApp>
  Create(rex::ui::WindowedAppContext &ctx) {
    return std::unique_ptr<Rockband1App>(
        new Rockband1App(ctx, "rockband1", PPCImageConfig));
  }

  void OnConfigurePaths(rex::PathConfig &paths) override {
    auto set = [](const std::string &value, std::filesystem::path &target) {
      if (!value.empty())
        target = std::filesystem::absolute(rex::to_path(value));
    };
    set(REXCVAR_GET(game_data_root), paths.game_data_root);
    set(REXCVAR_GET(user_data_root), paths.user_data_root);
    set(REXCVAR_GET(cache_root), paths.cache_root);
    set(REXCVAR_GET(update_data_root), paths.update_data_root);
    set(REXCVAR_GET(metadata_root), paths.metadata_root);
    std::filesystem::current_path(rex::filesystem::GetExecutableFolder());
    paths.config_path = "rockband1.toml";
  }

  void OnPostLoadXexImage() override {
    if (REXCVAR_GET(crash_diagnostics))
      rb1::diag::Start(REXCVAR_GET(native_x_renderer), REXCVAR_GET(native_x_renderer_resolution_scale));
    const std::string out_path = REXCVAR_GET(dump_image);
    if (!out_path.empty() && runtime() && runtime()->memory()) {
      const auto* img = runtime()->memory()->TranslateVirtual<const char*>(0x82000000u);
      std::ofstream out(out_path, std::ios::binary);
      out.write(img, 0x00A40000);
      out.close();
      std::exit(0);
    }
  }

  void OnPostSetup() override {
    rb1::diag::Mark("setup");
    if (window())
      window()->SetTitle("Rock Band");
    native_x_renderer::Initialize(
        rb1::NativeXRendererProfile(),
        runtime() ? runtime()->graphics_system() : nullptr,
        window(),
        runtime() ? runtime()->cache_root() : std::filesystem::path());
  }

  void OnPreLaunchModule() override { rb1::diag::Mark("launch"); }
  void OnShutdown() override { rb1::diag::Mark("shutdown"); }
};
