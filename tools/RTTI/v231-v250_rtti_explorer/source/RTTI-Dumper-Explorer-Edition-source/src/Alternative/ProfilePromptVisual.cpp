#include "stdafx.hpp"
#include "ProfilePromptVisual.hpp"

#include <Windows.h>

namespace RTTIAlternative
{
namespace
{
int Scale(int aLogicalPixels, std::uint32_t aDpi)
{
    const auto dpi = static_cast<int>(aDpi < 96 ? 96 : aDpi);
    return MulDiv(aLogicalPixels, dpi, 96);
}

PromptRect ScaleRect(PromptRect aRect, std::uint32_t aDpi)
{
    return {Scale(aRect.x, aDpi),
            Scale(aRect.y, aDpi),
            Scale(aRect.width, aDpi),
            Scale(aRect.height, aDpi)};
}
} // namespace

PromptPalette ProfilePromptPalette()
{
    return {0x0D0B12, 0x17131F, 0x20182C, 0x7C3AED, 0x9B6BFF, 0xF5F2FA, 0xA9A2B5};
}

PromptLayout MakeProfilePromptLayout(std::uint32_t aDpi)
{
    return {
        Scale(680, aDpi),
        Scale(360, aDpi),
        Scale(16, aDpi),
        ScaleRect({24, 16, 632, 48}, aDpi),
        ScaleRect({24, 80, 632, 196}, aDpi),
        ScaleRect({24, 292, 632, 44}, aDpi),
        ScaleRect({24, 116, 306, 140}, aDpi),
        ScaleRect({350, 116, 306, 140}, aDpi),
        ScaleRect({24, 298, 92, 32}, aDpi),
        ScaleRect({624, 20, 32, 32}, aDpi)};
}

int PromptRoundRectDiameter(int aRadius)
{
    return aRadius > 0 ? aRadius * 2 : 0;
}
} // namespace RTTIAlternative
