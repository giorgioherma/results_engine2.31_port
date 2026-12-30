#pragma once

#include <string_view>

#if defined(RED4_RTTIDUMPER_RUNTIME_2_31) && defined(RED4_RTTIDUMPER_RUNTIME_2_50)
#error "Only one RTTI Dumper Alternative runtime target may be selected"
#elif !defined(RED4_RTTIDUMPER_RUNTIME_2_31) && !defined(RED4_RTTIDUMPER_RUNTIME_2_50)
#error "An exact RTTI Dumper Alternative runtime target is required"
#endif

#if !defined(RTTI_ALTERNATIVE_GAME_VERSION) || !defined(RTTI_ALTERNATIVE_RED4EXT_VERSION) || \
    !defined(RTTI_ALTERNATIVE_SDK_COMMIT) || !defined(RTTI_ALTERNATIVE_ARTIFACT_NAME)
#error "RTTI Dumper Alternative target metadata is incomplete"
#endif

namespace RTTIAlternative
{
struct RuntimeTarget
{
    std::string_view id;
    std::string_view gameVersion;
    std::string_view red4extVersion;
    std::string_view sdkCommit;
    std::string_view artifactName;
};

inline constexpr std::string_view ProductName = "RTTI Dumper Alternative";
inline constexpr std::string_view ProductVersion = "1.0.0";

constexpr RuntimeTarget CurrentRuntimeTarget()
{
#if defined(RED4_RTTIDUMPER_RUNTIME_2_31)
    constexpr std::string_view id = "cp2077_2_31";
#else
    constexpr std::string_view id = "cp2077_2_50";
#endif
    return {id, RTTI_ALTERNATIVE_GAME_VERSION, RTTI_ALTERNATIVE_RED4EXT_VERSION, RTTI_ALTERNATIVE_SDK_COMMIT,
            RTTI_ALTERNATIVE_ARTIFACT_NAME};
}
} // namespace RTTIAlternative
