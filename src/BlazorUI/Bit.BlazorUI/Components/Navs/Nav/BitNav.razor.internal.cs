namespace Bit.BlazorUI;

public partial class BitNav<TItem>
{
    internal void SetIsExpanded(TItem item, bool value)
    {
        if (item is BitNavItem navItem)
        {
            navItem.IsExpanded = value;
        }

        if (item is BitNavOption navOption)
        {
            navOption.SetExpanded(value);
        }

        if (NameSelectors is null) return;

        item.SetValueToProperty(NameSelectors.IsExpanded.Name, value);
    }

    internal BitNavAriaCurrent GetAriaCurrent(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.AriaCurrent;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.AriaCurrent;
        }

        if (NameSelectors is null) return BitNavAriaCurrent.Page;

        if (NameSelectors.AriaCurrent.Selector is not null)
        {
            return NameSelectors.AriaCurrent.Selector!(item) ?? BitNavAriaCurrent.Page;
        }

        return NameSelectors.AriaCurrent.GetValue(item, BitNavAriaCurrent.Page) ?? BitNavAriaCurrent.Page;
    }

    internal string? GetAriaLabel(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.AriaLabel;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.AriaLabel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.AriaLabel.Selector is not null)
        {
            return NameSelectors.AriaLabel.Selector!(item);
        }

        return NameSelectors.AriaLabel.GetValue(item);
    }

    internal string? GetBadge(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Badge;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Badge;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Badge.Selector is not null)
        {
            return NameSelectors.Badge.Selector!(item);
        }

        return NameSelectors.Badge.GetValue(item);
    }

    internal string? GetBadgeAriaLabel(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.BadgeAriaLabel;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.BadgeAriaLabel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.BadgeAriaLabel.Selector is not null)
        {
            return NameSelectors.BadgeAriaLabel.Selector!(item);
        }

        return NameSelectors.BadgeAriaLabel.GetValue(item);
    }

    internal string? GetClass(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Class;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Class;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Class.Selector is not null)
        {
            return NameSelectors.Class.Selector!(item);
        }

        return NameSelectors.Class.GetValue(item);
    }

    internal List<TItem> GetChildItems(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.ChildItems as List<TItem> ?? [];
        }

        if (item is BitNavOption navOption)
        {
            return navOption.ChildItems as List<TItem> ?? [];
        }

        if (NameSelectors is null) return [];

        if (NameSelectors.ChildItems.Selector is not null)
        {
            return NameSelectors.ChildItems.Selector!(item) ?? [];
        }

        return NameSelectors.ChildItems.GetValue(item, [])!;
    }

    internal string? GetCollapseAriaLabel(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.CollapseAriaLabel;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.CollapseAriaLabel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.CollapseAriaLabel.Selector is not null)
        {
            return NameSelectors.CollapseAriaLabel.Selector!(item);
        }

        return NameSelectors.CollapseAriaLabel.GetValue(item);
    }

    internal object? GetData(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Data;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Data;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Data.Selector is not null)
        {
            return NameSelectors.Data.Selector!(item);
        }

        return NameSelectors.Data.GetValue(item);
    }

    internal string? GetDescription(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Description;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Description;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Description.Selector is not null)
        {
            return NameSelectors.Description.Selector!(item);
        }

        return NameSelectors.Description.GetValue(item);
    }

    internal bool GetDot(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Dot;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Dot;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.Dot.Selector is not null)
        {
            return NameSelectors.Dot.Selector!(item) ?? false;
        }

        return NameSelectors.Dot.GetValue(item, false) ?? false;
    }

    internal string? GetExpandAriaLabel(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.ExpandAriaLabel;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.ExpandAriaLabel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.ExpandAriaLabel.Selector is not null)
        {
            return NameSelectors.ExpandAriaLabel.Selector!(item);
        }

        return NameSelectors.ExpandAriaLabel.GetValue(item);
    }

    internal bool GetForceAnchor(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.ForceAnchor;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.ForceAnchor;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.ForceAnchor.Selector is not null)
        {
            return NameSelectors.ForceAnchor.Selector!(item) ?? false;
        }

        return NameSelectors.ForceAnchor.GetValue(item, false) ?? false;
    }

    // The classes of the chevron of the items that expand.
    internal string? ChevronCss => BitIconInfo.GetCss(ChevronDownIcon, ChevronDownIconName ?? "ChevronRight");

    // The classes of the icon of an item, null when it has none.
    internal string? GetIconCss(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return BitIconInfo.GetCss(navItem.Icon, navItem.IconName);
        }

        if (item is BitNavOption navOption)
        {
            return BitIconInfo.GetCss(navOption.Icon, navOption.IconName);
        }

        if (NameSelectors is null) return null;

        BitIconInfo? icon = null;
        if (NameSelectors.Icon.Selector is not null)
        {
            icon = NameSelectors.Icon.Selector!(item);
        }
        else
        {
            icon = NameSelectors.Icon.GetValue(item);
        }

        string? iconName = null;
        if (NameSelectors.IconName.Selector is not null)
        {
            iconName = NameSelectors.IconName.Selector!(item);
        }
        else
        {
            iconName = NameSelectors.IconName.GetValue(item);
        }

        return BitIconInfo.GetCss(icon, iconName);
    }

    internal string? GetIconName(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.IconName;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.IconName;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.IconName.Selector is not null)
        {
            return NameSelectors.IconName.Selector!(item);
        }

        return NameSelectors.IconName.GetValue(item);
    }

    internal bool GetIsDisabled(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.IsDisabled;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.IsDisabled;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.IsDisabled.Selector is not null)
        {
            return NameSelectors.IsDisabled.Selector!(item) ?? false;
        }

        return NameSelectors.IsDisabled.GetValue(item, false) ?? false;
    }

    internal bool? GetIsExpanded(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.IsExpanded;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.IsExpanded;
        }

        // A custom item type with no NameSelectors has no expansion property to read or write, so the
        // state is reported as unknown and the nav keeps it in its own dictionary instead.
        if (NameSelectors is null) return null;

        if (NameSelectors.IsExpanded.Selector is not null)
        {
            return NameSelectors.IsExpanded.Selector!(item) ?? false;
        }

        // Nor does a custom item type without a member of that name, NameSelectors or not: reporting the default
        // instead would leave every branch of it collapsed for good, since there is nothing to write a toggle to.
        if (item.HasProperty(NameSelectors.IsExpanded.Name) is false) return null;

        return NameSelectors.IsExpanded.GetValue(item, false);
    }

    internal bool GetIsSeparator(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.IsSeparator;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.IsSeparator;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.IsSeparator.Selector is not null)
        {
            return NameSelectors.IsSeparator.Selector!(item) ?? false;
        }

        return NameSelectors.IsSeparator.GetValue(item, false) ?? false;
    }

    internal string? GetKey(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Key;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Key;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Key.Selector is not null)
        {
            return NameSelectors.Key.Selector!(item);
        }

        return NameSelectors.Key.GetValue(item);
    }

    internal BitLinkRels? GetRel(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Rel;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Rel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Rel.Selector is not null)
        {
            return NameSelectors.Rel.Selector!(item);
        }

        return NameSelectors.Rel.GetValue(item);
    }

    internal string? GetStyle(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Style;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Style;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Style.Selector is not null)
        {
            return NameSelectors.Style.Selector!(item);
        }

        return NameSelectors.Style.GetValue(item);
    }

    internal RenderFragment<TItem>? GetSuffixTemplate(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.SuffixTemplate as RenderFragment<TItem>;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.SuffixTemplate as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.SuffixTemplate.Selector is not null)
        {
            return NameSelectors.SuffixTemplate.Selector!(item);
        }

        return NameSelectors.SuffixTemplate.GetValue(item);
    }

    internal string? GetTarget(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Target;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Target;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Target.Selector is not null)
        {
            return NameSelectors.Target.Selector!(item);
        }

        return NameSelectors.Target.GetValue(item);
    }

    internal RenderFragment<TItem>? GetTemplate(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Template as RenderFragment<TItem>;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Template as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Template.Selector is not null)
        {
            return NameSelectors.Template.Selector!(item);
        }

        return NameSelectors.Template.GetValue(item);
    }

    internal BitNavItemTemplateRenderMode GetTemplateRenderMode(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.TemplateRenderMode;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.TemplateRenderMode;
        }

        if (NameSelectors is null) return BitNavItemTemplateRenderMode.Normal;

        if (NameSelectors.TemplateRenderMode.Selector is not null)
        {
            return NameSelectors.TemplateRenderMode.Selector!(item) ?? BitNavItemTemplateRenderMode.Normal;
        }

        return NameSelectors.TemplateRenderMode.GetValue(item, BitNavItemTemplateRenderMode.Normal) ?? BitNavItemTemplateRenderMode.Normal;
    }

    internal string? GetText(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Text;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Text;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Text.Selector is not null)
        {
            return NameSelectors.Text.Selector!(item);
        }

        return NameSelectors.Text.GetValue(item);
    }

    internal string? GetTitle(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Title;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Title;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Title.Selector is not null)
        {
            return NameSelectors.Title.Selector!(item);
        }

        return NameSelectors.Title.GetValue(item);
    }

    internal string? GetUrl(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Url;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Url;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Url.Selector is not null)
        {
            return NameSelectors.Url.Selector!(item);
        }

        return NameSelectors.Url.GetValue(item);
    }

    internal IEnumerable<string>? GetAdditionalUrls(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.AdditionalUrls;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.AdditionalUrls;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.AdditionalUrls.Selector is not null)
        {
            return NameSelectors.AdditionalUrls.Selector!(item);
        }

        return NameSelectors.AdditionalUrls.GetValue(item);
    }

    internal BitNavMatch? GetMatch(TItem item)
    {
        if (item is BitNavItem navItem)
        {
            return navItem.Match;
        }

        if (item is BitNavOption navOption)
        {
            return navOption.Match;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Match.Selector is not null)
        {
            return NameSelectors.Match.Selector!(item);
        }

        return NameSelectors.Match.GetValue(item);
    }
}
