// Ken's Rage 2 recomp - installs DLC packages through the SDK's content manager.
//
// Put Xbox 360 content packages (the LIVE/CON files from a DLC dump) in a folder named "dlc"
// next to kr2.exe. At the next launch each one is checked and installed with the SDK's own
// IContentManager::InstallContent, which extracts it into user\0000000000000000\4B5607E3\00000002
// and writes the header (with the package's license bits) and manifest the runtime reads.
// Packages already installed are skipped, so this costs nothing on later launches.

#include "kr2_dlc.h"

#include <algorithm>
#include <exception>
#include <cctype>
#include <filesystem>
#include <string>
#include <system_error>
#include <vector>

#include <rex/kernel/title_runtime.h>
#include <rex/logging/log_category.h>
#include <rex/xam/content_manager.h>

#if defined(_WIN32)
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#endif

namespace kr2dlc {
namespace {

constexpr uint32_t kTitleId = 0x4B5607E3;  // Fist of the North Star: Ken's Rage 2

std::filesystem::path ExeDir() {
#if defined(_WIN32)
  std::wstring buf(32768, L'\0');
  DWORD n = GetModuleFileNameW(nullptr, buf.data(), static_cast<DWORD>(buf.size()));
  if (n == 0 || n >= buf.size()) return {};
  buf.resize(n);
  return std::filesystem::path(buf).parent_path();
#else
  std::error_code ec;
  auto p = std::filesystem::read_symlink("/proc/self/exe", ec);
  return ec ? std::filesystem::path() : p.parent_path();
#endif
}

bool EqualsIgnoreCase(const std::string& a, const std::string& b) {
  return a.size() == b.size() &&
         std::equal(a.begin(), a.end(), b.begin(), [](unsigned char x, unsigned char y) {
           return std::tolower(x) == std::tolower(y);
         });
}

}  // namespace

namespace {
void InstallPendingImpl(rex::kernel::TitleRuntime& title) {
  const std::filesystem::path exe_dir = ExeDir();
  if (exe_dir.empty()) return;
  const std::filesystem::path dir = exe_dir / "dlc";
  std::error_code ec;
  if (!std::filesystem::is_directory(dir, ec)) return;

  rex::xam::IContentManager& content = title.GetContentManager();
  const std::vector<rex::xam::InstalledPackage> installed = content.ListInstalledPackages(kTitleId);

  int added = 0, skipped = 0, failed = 0;
  for (std::filesystem::directory_iterator it(dir, ec), end; !ec && it != end; it.increment(ec)) {
    const std::filesystem::directory_entry& entry = *it;
    std::error_code fec;
    if (!entry.is_regular_file(fec)) continue;
    const std::filesystem::path& path = entry.path();
    const std::string name = path.filename().string();

    const bool already = std::any_of(installed.begin(), installed.end(), [&](const auto& p) {
      return EqualsIgnoreCase(p.data.GetFileName(), name);
    });
    if (already) {
      ++skipped;
      continue;
    }

    auto info = content.InspectPackage(path);
    if (!info) {
      REXLOG_WARN("kr2 dlc: '{}' is not a content package, skipped: {}", name,
                  info.error().GetDescription());
      ++failed;
      continue;
    }
    if (info->title_id != kTitleId) {
      REXLOG_WARN("kr2 dlc: '{}' is content for title {:08X}, not Ken's Rage 2, skipped", name,
                  info->title_id);
      ++failed;
      continue;
    }

    rex::xam::InstallOptions options;
    options.require_running_title = false;  // checked above; the guest has not started yet
    options.extract = true;
    auto result = content.InstallContent(path, options);
    if (result) {
      REXLOG_INFO("kr2 dlc: installed '{}'", name);
      ++added;
    } else {
      REXLOG_WARN("kr2 dlc: '{}' did not install: {}", name, result.error().GetDescription());
      ++failed;
    }
  }
  if (ec) REXLOG_WARN("kr2 dlc: could not list '{}': {}", dir.string(), ec.message());
  REXLOG_INFO("kr2 dlc: {} installed now, {} already installed, {} skipped", added, skipped, failed);
}
}  // namespace

void InstallPending(rex::kernel::TitleRuntime& title) {
  try {
    InstallPendingImpl(title);
  } catch (const std::exception& e) {
    REXLOG_WARN("kr2 dlc: install step stopped: {}", e.what());
  } catch (...) {
    REXLOG_WARN("kr2 dlc: install step stopped by an unknown error");
  }
}

}  // namespace kr2dlc
