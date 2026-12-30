using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;
using Tellurian.Trains.YardController.Model;
using YardController.Web.Components.Design;
using YardController.Web.Services;

namespace YardController.Web.Resources;

/// <summary>The texts of the design mode, each property looking up the text of its own name.</summary>
internal static class DesignMessages
{
    internal static ResourceManager ResourceManager { get; } = new("YardController.Web.Resources.DesignMessages", typeof(DesignMessages).Assembly);

    internal static string Design => Text();
    internal static string Title => Text();
    internal static string Undo => Text();
    internal static string Redo => Text();
    internal static string Apply => Text();
    internal static string Discard => Text();
    internal static string Cancel => Text();
    internal static string BackToYard => Text();
    internal static string Properties => Text();
    internal static string SelectHint => Text();
    internal static string Signal => Text();
    internal static string Point => Text();
    internal static string Label => Text();
    internal static string Platform => Text();
    internal static string Stretch => Text();
    internal static string Number => Text();
    internal static string DisplayedText => Text();
    internal static string Type => Text();
    internal static string Direction => Text();
    internal static string DirectionRight => Text();
    internal static string DirectionLeft => Text();
    internal static string Address => Text();
    internal static string FeedbackAddress => Text();
    internal static string Addresses => Text();
    internal static string CoupledWhenStraight => Text();
    internal static string CoupledWhenDiverging => Text();
    internal static string CoupledExample => Text();
    internal static string ArmIsStraight => Text();
    internal static string LabelText => Text();
    internal static string Side => Text();
    internal static string SideUnder => Text();
    internal static string SideOver => Text();
    internal static string ManualRelease => Text();
    internal static string LineInFile => Text();
    internal static string Delete => Text();
    internal static string ReferredToBy => Text();
    internal static string DeleteOnlyThis => Text();
    internal static string DeleteWithRoutes => Text();
    internal static string ReverseDirection => Text();
    internal static string Problems => Text();
    internal static string NoProblems => Text();
    internal static string Unapplied => Text();
    internal static string Applied => Text();
    internal static string NotAllowed => Text();
    internal static string YardInUse => Text();
    internal static string Faulty => Text();
    internal static string ChangedOnDisk => Text();
    internal static string Overwrite => Text();
    internal static string NotWritten => Text();
    internal static string ObstacleRoute => Text();
    internal static string ObstacleQueued => Text();
    internal static string ObstacleArea => Text();
    internal static string CannotOpen => Text();
    internal static string Unreadable => Text();
    internal static string DiscardQuestion => Text();
    internal static string LeaveQuestion => Text();
    internal static string Leave => Text();
    internal static string ClosedIsStraight => Text();
    internal static string ClosedIsDiverging => Text();
    internal static string OnlyStraight => Text();
    internal static string OnlyDiverging => Text();
    internal static string ReportedOn => Text();
    internal static string EndsReportedOn => Text();
    internal static string HintTrackStart => Text();
    internal static string HintTrackNext => Text();
    internal static string HintPoint => Text();
    internal static string HintSignal => Text();
    internal static string HintLabelStart => Text();
    internal static string HintLabelEnd => Text();
    internal static string HintMoveFrom => Text();
    internal static string HintMoveTo => Text();
    internal static string Finish => Text();
    internal static string NewLabel => Text();
    internal static string Move => Text();
    internal static string DeleteLink => Text();
    internal static string DeleteRun => Text();
    internal static string InsertColumn => Text();
    internal static string InsertRow => Text();
    internal static string DeleteColumn => Text();
    internal static string DeleteRow => Text();
    internal static string RoutesAffected => Text();
    internal static string RoutesLost => Text();
    internal static string RoutesRerouted => Text();
    internal static string DoAnyway => Text();
    internal static string LostExit => Text();
    internal static string Route => Text();
    internal static string HintRouteStart => Text();
    internal static string HintRouteNext => Text();
    internal static string MissingRoutes => Text();
    internal static string AddRoutesQuestion => Text();
    internal static string AddRoutes => Text();
    internal static string All => Text();
    internal static string None => Text();
    internal static string RoutesFromHere => Text();
    internal static string RoutePoints => Text();
    internal static string RoutePointsExample => Text();
    internal static string RoutePointsHelp => Text();
    internal static string RouteSignals => Text();
    internal static string RouteSignalsHelp => Text();
    internal static string RouteSets => Text();

    internal static string ToolName(DesignTool tool) => Text($"Tool{tool}");

    internal static string TypeName(SignalType type) => Text($"Type{type}");

    internal static string Refusal(StationEditRefusal refusal) => Text($"Refused{refusal}");

    internal static string Outcome(StationApplyOutcome outcome) => outcome switch
    {
        StationApplyOutcome.Applied => Applied,
        StationApplyOutcome.NotAllowed => NotAllowed,
        StationApplyOutcome.YardInUse => YardInUse,
        StationApplyOutcome.Faulty => Faulty,
        StationApplyOutcome.ChangedOnDisk => ChangedOnDisk,
        _ => NotWritten
    };

    internal static string Obstacle(StationObstacle obstacle) => With(obstacle.Kind switch
    {
        StationObstacleKind.RouteSet => ObstacleRoute,
        StationObstacleKind.RoutesQueued => ObstacleQueued,
        _ => ObstacleArea
    }, obstacle.Subject);

    internal static string With(string text, params object?[] arguments) => string.Format(CultureInfo.CurrentCulture, text, arguments);

    private static string Text([CallerMemberName] string name = "") => ResourceManager.GetString(name, CultureInfo.CurrentUICulture) ?? name;
}
