using YardController.Web.Resources;
using YardController.Web.Services;

namespace YardController.Web.Components.Design;

internal static class DesignItemExtensions
{
    extension(StationDesignSession session)
    {
        /// <summary>What an item is called where the designer sees it.</summary>
        public string NameOf(DesignItem item) => item switch
        {
            SignalItem signal => DesignMessages.With(DesignMessages.Signal, session.FindSignal(signal.Name)?.DisplayText is { } text && text != signal.Name ? $"{signal.Name} ({text})" : signal.Name),
            PointItem point => DesignMessages.With(DesignMessages.Point, point.Label),
            StretchItem stretch => DesignMessages.With(DesignMessages.Stretch, session.FindStretch(stretch.Number) is { } section ? $"{section.Number} ({section.From}–{section.To})" : stretch.Number),
            LabelItem label => DesignMessages.With(DesignMessages.Label, $"\"{session.FindLabel(label.LineNumber)?.Text}\""),
            PlatformItem platform => DesignMessages.With(DesignMessages.Platform, session.FindPlatform(platform.LineNumber) is { } definition ? $"{definition.Coordinates[0]}–{definition.Coordinates[^1]}" : ""),
            RouteItem route => DesignMessages.With(DesignMessages.Route, $"{route.FromSignal}–{route.ToSignal}")
        };
    }

    extension(string pointLabel)
    {
        /// <summary>The number of a point's label, without the letter of the half.</summary>
        public string PointNumberText => new([.. pointLabel.TakeWhile(char.IsDigit)]);
    }
}
