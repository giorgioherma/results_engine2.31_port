#pragma once

#include <cstdint>

namespace RTTIAlternative
{
struct PromptPalette
{
    std::uint32_t background;
    std::uint32_t surface;
    std::uint32_t hoverSurface;
    std::uint32_t accent;
    std::uint32_t accentHover;
    std::uint32_t primaryText;
    std::uint32_t secondaryText;
};

struct PromptRect
{
    int x;
    int y;
    int width;
    int height;

    constexpr bool operator==(const PromptRect&) const = default;
};

struct PromptLayout
{
    int windowWidth;
    int windowHeight;
    int cornerRadius;
    PromptRect header;
    PromptRect body;
    PromptRect footer;
    PromptRect explorerCard;
    PromptRect fullCard;
    PromptRect cancelButton;
    PromptRect closeButton;
};

PromptPalette ProfilePromptPalette();
PromptLayout MakeProfilePromptLayout(std::uint32_t aDpi);
int PromptRoundRectDiameter(int aRadius);
} // namespace RTTIAlternative
