// Ken's Rage 2 recomp - installs DLC packages through the SDK's content manager.
#pragma once

namespace rex::kernel {
class TitleRuntime;
}

namespace kr2dlc {

/// Installs every Ken's Rage 2 content package in the "dlc" folder next to kr2.exe that is not
/// installed yet. Never fails the launch: problems are logged and the package is skipped.
void InstallPending(rex::kernel::TitleRuntime& title);

}  // namespace kr2dlc
