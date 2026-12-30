#include "stdafx.hpp"
#include "ProfilePrompt.hpp"
#include "ProfilePromptVisual.hpp"

#include <stdexcept>

namespace RTTIAlternative
{
namespace
{
constexpr wchar_t PromptWindowClass[] = L"RTTIDumperAlternativeProfilePrompt";
constexpr int CloseProfileButtonId = 1003;

struct PromptResources
{
    HFONT titleFont{};
    HFONT captionFont{};
    HFONT bodyFont{};
    HFONT cardTitleFont{};
    HFONT badgeFont{};
    HFONT smallFont{};
    HBRUSH backgroundBrush{};
    HBRUSH surfaceBrush{};
    HBRUSH hoverBrush{};
    HBRUSH accentBrush{};
    HPEN borderPen{};
    HPEN accentPen{};
    HPEN accentHoverPen{};
};

struct PromptContext
{
    Profile defaultProfile{Profile::Full};
    ProfileChoice choice{ProfileChoice::Cancelled};
    bool completed{false};
    std::uint32_t dpi{96};
    PromptPalette palette{};
    PromptLayout layout{};
    PromptResources resources{};
    HWND explorerButton{};
    HWND fullButton{};
    HWND cancelButton{};
    HWND closeButton{};
};

COLORREF ToColor(std::uint32_t aRgb)
{
    return RGB((aRgb >> 16) & 0xFF, (aRgb >> 8) & 0xFF, aRgb & 0xFF);
}

RECT ToRect(PromptRect aRect)
{
    return {aRect.x, aRect.y, aRect.x + aRect.width, aRect.y + aRect.height};
}

int ScaleForDpi(int aValue, std::uint32_t aDpi)
{
    return MulDiv(aValue, static_cast<int>(aDpi < 96 ? 96 : aDpi), 96);
}

std::uint32_t WindowDpi(HWND aWindow)
{
    using GetDpiForWindowFunction = UINT(WINAPI*)(HWND);
    static const auto getDpiForWindow = reinterpret_cast<GetDpiForWindowFunction>(
        GetProcAddress(GetModuleHandleW(L"user32.dll"), "GetDpiForWindow"));
    if (getDpiForWindow)
        return getDpiForWindow(aWindow);

    HDC dc = GetDC(aWindow);
    const auto dpi = dc ? static_cast<std::uint32_t>(GetDeviceCaps(dc, LOGPIXELSX)) : 96u;
    if (dc)
        ReleaseDC(aWindow, dc);
    return dpi < 96 ? 96 : dpi;
}

HFONT CreatePromptFont(std::uint32_t aDpi, int aPointSize, int aWeight)
{
    return CreateFontW(-MulDiv(aPointSize, static_cast<int>(aDpi), 72), 0, 0, 0, aWeight,
                       FALSE, FALSE, FALSE, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                       CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH | FF_DONTCARE,
                       L"Segoe UI");
}

void DestroyPromptResources(PromptResources& aResources)
{
    const HGDIOBJ objects[] = {
        aResources.titleFont, aResources.captionFont, aResources.bodyFont,
        aResources.cardTitleFont, aResources.badgeFont, aResources.smallFont,
        aResources.backgroundBrush, aResources.surfaceBrush, aResources.hoverBrush,
        aResources.accentBrush, aResources.borderPen, aResources.accentPen,
        aResources.accentHoverPen};
    for (const auto object : objects)
    {
        if (object)
            DeleteObject(object);
    }
    aResources = {};
}

bool CreatePromptResources(PromptContext& aContext)
{
    auto& resources = aContext.resources;
    resources.titleFont = CreatePromptFont(aContext.dpi, 18, FW_SEMIBOLD);
    resources.captionFont = CreatePromptFont(aContext.dpi, 9, FW_BOLD);
    resources.bodyFont = CreatePromptFont(aContext.dpi, 11, FW_NORMAL);
    resources.cardTitleFont = CreatePromptFont(aContext.dpi, 15, FW_SEMIBOLD);
    resources.badgeFont = CreatePromptFont(aContext.dpi, 8, FW_BOLD);
    resources.smallFont = CreatePromptFont(aContext.dpi, 9, FW_NORMAL);
    resources.backgroundBrush = CreateSolidBrush(ToColor(aContext.palette.background));
    resources.surfaceBrush = CreateSolidBrush(ToColor(aContext.palette.surface));
    resources.hoverBrush = CreateSolidBrush(ToColor(aContext.palette.hoverSurface));
    resources.accentBrush = CreateSolidBrush(ToColor(aContext.palette.accent));
    resources.borderPen = CreatePen(PS_SOLID, 1, ToColor(aContext.palette.hoverSurface));
    resources.accentPen = CreatePen(PS_SOLID, ScaleForDpi(2, aContext.dpi), ToColor(aContext.palette.accent));
    resources.accentHoverPen = CreatePen(PS_SOLID, ScaleForDpi(2, aContext.dpi), ToColor(aContext.palette.accentHover));
    return resources.titleFont && resources.captionFont && resources.bodyFont && resources.cardTitleFont &&
           resources.badgeFont && resources.smallFont && resources.backgroundBrush && resources.surfaceBrush &&
           resources.hoverBrush && resources.accentBrush && resources.borderPen && resources.accentPen &&
           resources.accentHoverPen;
}

BOOL CALLBACK FindVisibleProcessWindow(HWND aWindow, LPARAM aResult)
{
    DWORD processId = 0;
    GetWindowThreadProcessId(aWindow, &processId);
    if (processId != GetCurrentProcessId() || !IsWindowVisible(aWindow) || GetWindow(aWindow, GW_OWNER))
        return TRUE;
    *reinterpret_cast<HWND*>(aResult) = aWindow;
    return FALSE;
}

HWND FindDialogOwner()
{
    HWND owner = nullptr;
    EnumWindows(FindVisibleProcessWindow, reinterpret_cast<LPARAM>(&owner));
    return owner;
}

void ApplyRoundedRegion(HWND aWindow, const PromptLayout& aLayout)
{
    HRGN region = CreateRoundRectRgn(0, 0, aLayout.windowWidth + 1, aLayout.windowHeight + 1,
                                     PromptRoundRectDiameter(aLayout.cornerRadius),
                                     PromptRoundRectDiameter(aLayout.cornerRadius));
    if (region && !SetWindowRgn(aWindow, region, TRUE))
        DeleteObject(region);
}

void PositionControl(HWND aControl, PromptRect aRect)
{
    SetWindowPos(aControl, nullptr, aRect.x, aRect.y, aRect.width, aRect.height,
                 SWP_NOACTIVATE | SWP_NOZORDER);
}

void LayoutControls(const PromptContext& aContext)
{
    PositionControl(aContext.explorerButton, aContext.layout.explorerCard);
    PositionControl(aContext.fullButton, aContext.layout.fullCard);
    PositionControl(aContext.cancelButton, aContext.layout.cancelButton);
    PositionControl(aContext.closeButton, aContext.layout.closeButton);
}

HWND CreateOwnerDrawButton(HWND aParent, HINSTANCE aInstance, const wchar_t* aAccessibleText,
                           int aId, PromptRect aRect, bool aTabStop)
{
    DWORD style = WS_CHILD | WS_VISIBLE | BS_OWNERDRAW | BS_NOTIFY;
    if (aTabStop)
        style |= WS_TABSTOP;
    return CreateWindowExW(0, L"BUTTON", aAccessibleText, style, aRect.x, aRect.y,
                           aRect.width, aRect.height, aParent,
                           reinterpret_cast<HMENU>(static_cast<INT_PTR>(aId)), aInstance, nullptr);
}

void DrawTextLine(HDC aDc, HFONT aFont, COLORREF aColor, const wchar_t* aText,
                  RECT aBounds, UINT aFormat)
{
    const auto previousFont = SelectObject(aDc, aFont);
    SetBkMode(aDc, TRANSPARENT);
    SetTextColor(aDc, aColor);
    DrawTextW(aDc, const_cast<wchar_t*>(aText), -1, &aBounds, aFormat);
    SelectObject(aDc, previousFont);
}

void DrawRoundedSurface(HDC aDc, RECT aBounds, HBRUSH aBrush, HPEN aPen, int aRadius)
{
    const auto previousBrush = SelectObject(aDc, aBrush);
    const auto previousPen = SelectObject(aDc, aPen);
    const int diameter = PromptRoundRectDiameter(aRadius);
    RoundRect(aDc, aBounds.left, aBounds.top, aBounds.right, aBounds.bottom, diameter, diameter);
    SelectObject(aDc, previousPen);
    SelectObject(aDc, previousBrush);
}

void FillOwnerDrawBackground(const DRAWITEMSTRUCT& aDraw, const PromptContext& aContext)
{
    RECT bounds = aDraw.rcItem;
    FillRect(aDraw.hDC, &bounds, aContext.resources.backgroundBrush);
}

void DrawProfileCard(const DRAWITEMSTRUCT& aDraw, PromptContext& aContext, bool aExplorer)
{
    RECT bounds = aDraw.rcItem;
    FillOwnerDrawBackground(aDraw, aContext);
    const bool pressed = (aDraw.itemState & ODS_SELECTED) != 0;
    const bool focused = (aDraw.itemState & ODS_FOCUS) != 0;
    const bool hovered = (aDraw.itemState & ODS_HOTLIGHT) != 0;
    const bool isDefault = (aContext.defaultProfile == Profile::Explorer) == aExplorer;
    const auto brush = pressed || hovered ? aContext.resources.hoverBrush : aContext.resources.surfaceBrush;
    const auto pen = focused || hovered ? aContext.resources.accentHoverPen :
                     isDefault ? aContext.resources.accentPen : aContext.resources.borderPen;
    DrawRoundedSurface(aDraw.hDC, bounds, brush, pen, ScaleForDpi(12, aContext.dpi));

    const int inset = ScaleForDpi(20, aContext.dpi);
    RECT titleBounds{bounds.left + inset, bounds.top + ScaleForDpi(16, aContext.dpi),
                     bounds.right - inset, bounds.top + ScaleForDpi(44, aContext.dpi)};
    DrawTextLine(aDraw.hDC, aContext.resources.cardTitleFont, ToColor(aContext.palette.primaryText),
                 aExplorer ? L"Explorer" : L"Full", titleBounds,
                 DT_LEFT | DT_SINGLELINE | DT_VCENTER);

    RECT badgeBounds{bounds.left + inset, bounds.top + ScaleForDpi(50, aContext.dpi),
                     bounds.right - inset, bounds.top + ScaleForDpi(68, aContext.dpi)};
    DrawTextLine(aDraw.hDC, aContext.resources.badgeFont, ToColor(aContext.palette.accentHover),
                 aExplorer ? L"JSON + INDEX" : L"ALL FORMATS", badgeBounds,
                 DT_LEFT | DT_SINGLELINE | DT_VCENTER);

    RECT descriptionBounds{bounds.left + inset, bounds.top + ScaleForDpi(78, aContext.dpi),
                           bounds.right - inset, bounds.bottom - ScaleForDpi(14, aContext.dpi)};
    DrawTextLine(aDraw.hDC, aContext.resources.smallFont, ToColor(aContext.palette.secondaryText),
                 aExplorer ? L"Fast output optimized for navigation\nand version comparison."
                           : L"Complete legacy and structured output\nfor archival or compatibility work.",
                 descriptionBounds, DT_LEFT | DT_WORDBREAK | DT_NOPREFIX);

    if (isDefault)
    {
        RECT defaultBounds{bounds.right - ScaleForDpi(82, aContext.dpi),
                           bounds.top + ScaleForDpi(16, aContext.dpi), bounds.right - inset,
                           bounds.top + ScaleForDpi(36, aContext.dpi)};
        DrawTextLine(aDraw.hDC, aContext.resources.badgeFont, ToColor(aContext.palette.accentHover),
                     L"DEFAULT", defaultBounds, DT_RIGHT | DT_SINGLELINE | DT_VCENTER);
    }

    if (focused)
    {
        RECT focusBounds = bounds;
        InflateRect(&focusBounds, -ScaleForDpi(5, aContext.dpi), -ScaleForDpi(5, aContext.dpi));
        DrawFocusRect(aDraw.hDC, &focusBounds);
    }
}

void DrawCompactButton(const DRAWITEMSTRUCT& aDraw, PromptContext& aContext, const wchar_t* aText)
{
    RECT bounds = aDraw.rcItem;
    FillOwnerDrawBackground(aDraw, aContext);
    const bool active = (aDraw.itemState & (ODS_SELECTED | ODS_HOTLIGHT)) != 0;
    const bool focused = (aDraw.itemState & ODS_FOCUS) != 0;
    DrawRoundedSurface(aDraw.hDC, bounds,
                       active ? aContext.resources.hoverBrush : aContext.resources.surfaceBrush,
                       focused ? aContext.resources.accentHoverPen : aContext.resources.borderPen,
                       ScaleForDpi(8, aContext.dpi));
    DrawTextLine(aDraw.hDC, aContext.resources.smallFont, ToColor(aContext.palette.primaryText),
                 aText, bounds, DT_CENTER | DT_SINGLELINE | DT_VCENTER);
}

void DrawCloseButton(const DRAWITEMSTRUCT& aDraw, PromptContext& aContext)
{
    RECT bounds = aDraw.rcItem;
    FillOwnerDrawBackground(aDraw, aContext);
    if ((aDraw.itemState & (ODS_SELECTED | ODS_HOTLIGHT)) != 0)
        DrawRoundedSurface(aDraw.hDC, bounds, aContext.resources.hoverBrush,
                           aContext.resources.accentHoverPen, ScaleForDpi(8, aContext.dpi));
    const auto previousPen = SelectObject(aDraw.hDC,
                                          (aDraw.itemState & ODS_HOTLIGHT) != 0
                                              ? aContext.resources.accentHoverPen
                                              : aContext.resources.accentPen);
    const int inset = ScaleForDpi(10, aContext.dpi);
    MoveToEx(aDraw.hDC, bounds.left + inset, bounds.top + inset, nullptr);
    LineTo(aDraw.hDC, bounds.right - inset, bounds.bottom - inset);
    MoveToEx(aDraw.hDC, bounds.right - inset, bounds.top + inset, nullptr);
    LineTo(aDraw.hDC, bounds.left + inset, bounds.bottom - inset);
    SelectObject(aDraw.hDC, previousPen);
}

void PaintPrompt(HWND aWindow, PromptContext& aContext)
{
    PAINTSTRUCT paint{};
    HDC targetDc = BeginPaint(aWindow, &paint);
    HDC memoryDc = CreateCompatibleDC(targetDc);
    HBITMAP bitmap = memoryDc ? CreateCompatibleBitmap(targetDc, aContext.layout.windowWidth,
                                                        aContext.layout.windowHeight) : nullptr;
    if (!memoryDc || !bitmap)
    {
        RECT client{};
        GetClientRect(aWindow, &client);
        FillRect(targetDc, &client, aContext.resources.backgroundBrush);
        if (bitmap)
            DeleteObject(bitmap);
        if (memoryDc)
            DeleteDC(memoryDc);
        EndPaint(aWindow, &paint);
        return;
    }

    const auto previousBitmap = SelectObject(memoryDc, bitmap);
    RECT client{0, 0, aContext.layout.windowWidth, aContext.layout.windowHeight};
    FillRect(memoryDc, &client, aContext.resources.backgroundBrush);
    DrawRoundedSurface(memoryDc, client, aContext.resources.backgroundBrush,
                       aContext.resources.accentPen, aContext.layout.cornerRadius);

    const int centerX = ScaleForDpi(34, aContext.dpi);
    const int centerY = ScaleForDpi(40, aContext.dpi);
    const int radius = ScaleForDpi(7, aContext.dpi);
    POINT diamond[] = {{centerX, centerY - radius}, {centerX + radius, centerY},
                       {centerX, centerY + radius}, {centerX - radius, centerY}};
    const auto previousBrush = SelectObject(memoryDc, aContext.resources.accentBrush);
    const auto previousPen = SelectObject(memoryDc, aContext.resources.accentPen);
    Polygon(memoryDc, diamond, 4);
    SelectObject(memoryDc, previousPen);
    SelectObject(memoryDc, previousBrush);

    RECT titleBounds{ScaleForDpi(54, aContext.dpi), ScaleForDpi(18, aContext.dpi),
                     ScaleForDpi(420, aContext.dpi), ScaleForDpi(48, aContext.dpi)};
    DrawTextLine(memoryDc, aContext.resources.titleFont, ToColor(aContext.palette.primaryText),
                 L"RTTI Dumper Alternative", titleBounds, DT_LEFT | DT_SINGLELINE | DT_VCENTER);
    RECT captionBounds{ScaleForDpi(54, aContext.dpi), ScaleForDpi(46, aContext.dpi),
                       ScaleForDpi(420, aContext.dpi), ScaleForDpi(64, aContext.dpi)};
    DrawTextLine(memoryDc, aContext.resources.captionFont, ToColor(aContext.palette.accentHover),
                 L"PROFILE SELECTION", captionBounds, DT_LEFT | DT_SINGLELINE | DT_VCENTER);

    RECT instructionBounds{aContext.layout.body.x, aContext.layout.body.y,
                           aContext.layout.body.x + aContext.layout.body.width,
                           aContext.layout.body.y + ScaleForDpi(28, aContext.dpi)};
    DrawTextLine(memoryDc, aContext.resources.bodyFont, ToColor(aContext.palette.primaryText),
                 L"Choose the dump profile for this run", instructionBounds,
                 DT_LEFT | DT_SINGLELINE | DT_VCENTER);
    RECT hintBounds{ScaleForDpi(210, aContext.dpi), aContext.layout.footer.y,
                    aContext.layout.footer.x + aContext.layout.footer.width,
                    aContext.layout.footer.y + aContext.layout.footer.height};
    DrawTextLine(memoryDc, aContext.resources.smallFont, ToColor(aContext.palette.secondaryText),
                 L"TAB navigate   ENTER select   ESC cancel", hintBounds,
                 DT_RIGHT | DT_SINGLELINE | DT_VCENTER);

    BitBlt(targetDc, 0, 0, aContext.layout.windowWidth, aContext.layout.windowHeight,
           memoryDc, 0, 0, SRCCOPY);
    SelectObject(memoryDc, previousBitmap);
    DeleteObject(bitmap);
    DeleteDC(memoryDc);
    EndPaint(aWindow, &paint);
}

void CompletePrompt(HWND aWindow, PromptContext& aContext, ProfileChoice aChoice)
{
    aContext.choice = aChoice;
    aContext.completed = true;
    DestroyWindow(aWindow);
}

LRESULT CALLBACK PromptWindowProcedure(HWND aWindow, UINT aMessage, WPARAM aWParam, LPARAM aLParam)
{
    if (aMessage == WM_NCCREATE)
    {
        const auto* creation = reinterpret_cast<const CREATESTRUCTW*>(aLParam);
        SetWindowLongPtrW(aWindow, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(creation->lpCreateParams));
    }

    auto* context = reinterpret_cast<PromptContext*>(GetWindowLongPtrW(aWindow, GWLP_USERDATA));
    switch (aMessage)
    {
    case WM_CREATE:
    {
        if (!context)
            return -1;
        context->dpi = WindowDpi(aWindow);
        if (context->dpi < 96)
            context->dpi = 96;
        context->palette = ProfilePromptPalette();
        context->layout = MakeProfilePromptLayout(context->dpi);
        if (!CreatePromptResources(*context))
        {
            DestroyPromptResources(context->resources);
            return -1;
        }

        const auto instance = reinterpret_cast<HINSTANCE>(GetWindowLongPtrW(aWindow, GWLP_HINSTANCE));
        context->explorerButton = CreateOwnerDrawButton(aWindow, instance, L"Explorer - JSON and index",
                                                        ExplorerProfileButtonId,
                                                        context->layout.explorerCard, true);
        context->fullButton = CreateOwnerDrawButton(aWindow, instance, L"Full - all output formats",
                                                    FullProfileButtonId, context->layout.fullCard, true);
        context->cancelButton = CreateOwnerDrawButton(aWindow, instance, L"Cancel", IDCANCEL,
                                                      context->layout.cancelButton, true);
        context->closeButton = CreateOwnerDrawButton(aWindow, instance, L"Close", CloseProfileButtonId,
                                                     context->layout.closeButton, false);
        if (!context->explorerButton || !context->fullButton || !context->cancelButton || !context->closeButton)
        {
            DestroyPromptResources(context->resources);
            return -1;
        }
        ApplyRoundedRegion(aWindow, context->layout);
        return 0;
    }
    case WM_COMMAND:
        if (context && HIWORD(aWParam) == BN_CLICKED)
        {
            switch (LOWORD(aWParam))
            {
            case ExplorerProfileButtonId:
                CompletePrompt(aWindow, *context, ProfileChoice::Explorer);
                break;
            case FullProfileButtonId:
                CompletePrompt(aWindow, *context, ProfileChoice::Full);
                break;
            case IDCANCEL:
            case CloseProfileButtonId:
                CompletePrompt(aWindow, *context, ProfileChoice::Cancelled);
                break;
            default:
                break;
            }
        }
        return 0;
    case WM_DRAWITEM:
        if (context)
        {
            const auto* draw = reinterpret_cast<const DRAWITEMSTRUCT*>(aLParam);
            switch (draw->CtlID)
            {
            case ExplorerProfileButtonId:
                DrawProfileCard(*draw, *context, true);
                return TRUE;
            case FullProfileButtonId:
                DrawProfileCard(*draw, *context, false);
                return TRUE;
            case IDCANCEL:
                DrawCompactButton(*draw, *context, L"Cancel");
                return TRUE;
            case CloseProfileButtonId:
                DrawCloseButton(*draw, *context);
                return TRUE;
            default:
                break;
            }
        }
        break;
    case WM_PAINT:
        if (context)
        {
            PaintPrompt(aWindow, *context);
            return 0;
        }
        break;
    case WM_ERASEBKGND:
        return TRUE;
    case WM_NCHITTEST:
        if (context)
        {
            POINT point{static_cast<LONG>(static_cast<short>(LOWORD(aLParam))),
                        static_cast<LONG>(static_cast<short>(HIWORD(aLParam)))};
            ScreenToClient(aWindow, &point);
            const RECT closeBounds = ToRect(context->layout.closeButton);
            const int headerBottom = context->layout.header.y + context->layout.header.height;
            if (point.y >= 0 && point.y < headerBottom && !PtInRect(&closeBounds, point))
                return HTCAPTION;
        }
        return HTCLIENT;
    case WM_DPICHANGED:
        if (context)
        {
            context->dpi = HIWORD(aWParam);
            context->layout = MakeProfilePromptLayout(context->dpi);
            DestroyPromptResources(context->resources);
            if (!CreatePromptResources(*context))
            {
                CompletePrompt(aWindow, *context, ProfileChoice::Cancelled);
                return 0;
            }
            const auto* suggested = reinterpret_cast<const RECT*>(aLParam);
            SetWindowPos(aWindow, HWND_TOPMOST, suggested->left, suggested->top,
                         context->layout.windowWidth, context->layout.windowHeight, SWP_NOACTIVATE);
            LayoutControls(*context);
            ApplyRoundedRegion(aWindow, context->layout);
            InvalidateRect(aWindow, nullptr, TRUE);
            return 0;
        }
        break;
    case WM_CLOSE:
        if (context)
            CompletePrompt(aWindow, *context, ProfileChoice::Cancelled);
        else
            DestroyWindow(aWindow);
        return 0;
    case WM_DESTROY:
        if (context)
            DestroyPromptResources(context->resources);
        return 0;
    default:
        break;
    }
    return DefWindowProcW(aWindow, aMessage, aWParam, aLParam);
}

void RegisterPromptWindowClass(HINSTANCE aInstance)
{
    WNDCLASSEXW windowClass{};
    windowClass.cbSize = sizeof(windowClass);
    windowClass.style = CS_HREDRAW | CS_VREDRAW;
    windowClass.lpfnWndProc = PromptWindowProcedure;
    windowClass.hInstance = aInstance;
    windowClass.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    windowClass.lpszClassName = PromptWindowClass;
    if (!RegisterClassExW(&windowClass) && GetLastError() != ERROR_CLASS_ALREADY_EXISTS)
        throw std::runtime_error("RTTI Dumper Alternative could not register its profile window");
}

POINT PromptPosition(HWND aOwner, const PromptLayout& aLayout)
{
    const HMONITOR monitor = MonitorFromWindow(aOwner, MONITOR_DEFAULTTOPRIMARY);
    MONITORINFO monitorInfo{};
    monitorInfo.cbSize = sizeof(monitorInfo);
    if (monitor && GetMonitorInfoW(monitor, &monitorInfo))
    {
        const RECT bounds = monitorInfo.rcWork;
        return {(bounds.left + bounds.right - aLayout.windowWidth) / 2,
                (bounds.top + bounds.bottom - aLayout.windowHeight) / 2};
    }
    return {(GetSystemMetrics(SM_CXSCREEN) - aLayout.windowWidth) / 2,
            (GetSystemMetrics(SM_CYSCREEN) - aLayout.windowHeight) / 2};
}
} // namespace

ProfileChoice PromptForProfile(Profile aDefaultProfile)
{
    const HINSTANCE instance = GetModuleHandleW(nullptr);
    RegisterPromptWindowClass(instance);

    PromptContext context;
    context.defaultProfile = aDefaultProfile;
    context.palette = ProfilePromptPalette();
    HWND owner = FindDialogOwner();
    context.dpi = owner ? WindowDpi(owner) : 96;
    if (context.dpi < 96)
        context.dpi = 96;
    context.layout = MakeProfilePromptLayout(context.dpi);
    const POINT position = PromptPosition(owner, context.layout);
    HWND window = CreateWindowExW(WS_EX_TOPMOST | WS_EX_CONTROLPARENT | WS_EX_TOOLWINDOW,
                                  PromptWindowClass, L"RTTI Dumper Alternative - Profile Selection",
                                  WS_POPUP, position.x, position.y, context.layout.windowWidth,
                                  context.layout.windowHeight, owner, nullptr, instance, &context);
    if (!window)
        throw std::runtime_error("RTTI Dumper Alternative could not create its profile window");

    const bool ownerWasEnabled = owner && IsWindowEnabled(owner);
    if (ownerWasEnabled)
        EnableWindow(owner, FALSE);

    ShowWindow(window, SW_SHOWNORMAL);
    SetWindowPos(window, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
    SetForegroundWindow(window);
    SetFocus(aDefaultProfile == Profile::Explorer ? context.explorerButton : context.fullButton);
    UpdateWindow(window);

    MSG message{};
    while (IsWindow(window))
    {
        const int result = GetMessageW(&message, nullptr, 0, 0);
        if (result < 0)
        {
            DestroyWindow(window);
            if (ownerWasEnabled)
                EnableWindow(owner, TRUE);
            throw std::runtime_error("RTTI Dumper Alternative profile window message loop failed");
        }
        if (result == 0)
        {
            DestroyWindow(window);
            PostQuitMessage(static_cast<int>(message.wParam));
            break;
        }
        if (message.message == WM_KEYDOWN && message.wParam == VK_ESCAPE)
        {
            SendMessageW(window, WM_COMMAND, MAKEWPARAM(IDCANCEL, BN_CLICKED), 0);
            continue;
        }
        if (message.message == WM_KEYDOWN && message.wParam == VK_RETURN)
        {
            const HWND focus = GetFocus();
            if (focus == context.explorerButton || focus == context.fullButton || focus == context.cancelButton)
            {
                SendMessageW(focus, BM_CLICK, 0, 0);
                continue;
            }
        }
        if (!IsDialogMessageW(window, &message))
        {
            TranslateMessage(&message);
            DispatchMessageW(&message);
        }
    }

    if (ownerWasEnabled)
    {
        EnableWindow(owner, TRUE);
        SetForegroundWindow(owner);
    }
    return context.completed ? context.choice : ProfileChoice::Cancelled;
}
} // namespace RTTIAlternative
