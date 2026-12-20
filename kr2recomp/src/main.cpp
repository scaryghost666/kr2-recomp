// kr2 - ReXGlue Recompiled Project

#include <rex/app/title_app.h>

#include "generated/default/kr2_init.h"
#include "kr2_dlc.h"

class Kr2App : public rex::app::TitleApp {
 public:
  Kr2App() : TitleApp("kr2", kPPCImageConfig) {}

 protected:
  // Installs DLC packages dropped in the "dlc" folder next to kr2.exe (see kr2_dlc.cpp).
  rex::Result<void> OnTitleLaunch(rex::kernel::TitleRuntime& title) override {
    kr2dlc::InstallPending(title);
    return TitleApp::OnTitleLaunch(title);
  }
};

REX_TITLE_APP(Kr2App)
