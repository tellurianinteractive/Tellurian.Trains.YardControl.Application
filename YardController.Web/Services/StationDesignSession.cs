using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;
using Tellurian.Trains.YardController.Model.Validation;

namespace YardController.Web.Services;

/// <summary>
/// The draft of a station being changed in one browser page. Every change is read back before it
/// is kept, and one that cannot be read, or that loses the object it was made to, is refused.
/// </summary>
public sealed partial class StationDesignSession(IStationFileStore store)
{
    private StationDocumentHistory? _history;
    private StationDocument? _checkedDocument;
    private IReadOnlyList<StationDiagnostic> _problems = [];
    private IReadOnlyDictionary<int, OccupancySectionTrack> _stretchTracks = new Dictionary<int, OccupancySectionTrack>();

    public string StationName { get; private set; } = "";

    /// <summary>False where there is no file that can be edited.</summary>
    public bool IsOpen => _history is not null;

    /// <summary>The station as it is drafted; null only where the file could not be read to begin with.</summary>
    public UnifiedStationData? Station => _history?.Current.Reading.Data;

    public bool CanUndo => _history?.CanUndo ?? false;
    public bool CanRedo => _history?.CanRedo ?? false;
    public bool HasChanges => _history?.HasChanges ?? false;

    public DesignItem? Selected { get; private set; }

    /// <summary>Everything wrong with the draft: what the parser finds, and routes that cannot be set.</summary>
    public IReadOnlyList<StationDiagnostic> Problems
    {
        get
        {
            Check();
            return _problems;
        }
    }

    /// <summary>The track each detection stretch covers.</summary>
    public IReadOnlyDictionary<int, OccupancySectionTrack> StretchTracks
    {
        get
        {
            Check();
            return _stretchTracks;
        }
    }

    private StationDocument Document => _history?.Current ?? throw new InvalidOperationException("No station is open.");

    public async Task OpenAsync(string stationName, CancellationToken cancellationToken = default)
    {
        StationName = stationName;
        Selected = null;
        _history = await store.ReadAsync(stationName, cancellationToken) is { } text ? new(new StationDocument(text)) : null;
    }

    public async Task<StationApplyOutcome> ApplyAsync(bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if (_history is null) return StationApplyOutcome.NotWritten;
        var applied = Document.Text;
        var outcome = await store.ApplyAsync(StationName, _history.SavedText, applied, overwrite, cancellationToken);
        if (outcome != StationApplyOutcome.Applied) return outcome;

        _history.MarkSaved(applied);
        // Loading a station without detection stretches adds them to its file, which is then what
        // the draft goes on from.
        if (await store.ReadAsync(StationName, cancellationToken) is { } loaded && loaded != applied && Document.Text == applied)
        {
            _history.Change(new StationDocument(loaded));
            _history.MarkSaved(loaded);
        }
        return outcome;
    }

    public void Undo()
    {
        HasLostExit = false;
        _history?.Undo();
        KeepSelectionIfFound();
    }

    public void Redo()
    {
        HasLostExit = false;
        _history?.Redo();
        KeepSelectionIfFound();
    }

    public void Select(DesignItem? item) => Selected = item is not null && Find(item) is not null ? item : null;

    public SignalDefinition? FindSignal(string name) => Find(new SignalItem(name)) as SignalDefinition;

    public SignalHardware? HardwareOf(string signalName) => Station?.SignalAddresses.FirstOrDefault(hardware => hardware.SignalName == signalName);

    public PointDefinition? FindPoint(string label) => Find(new PointItem(label)) as PointDefinition;

    /// <summary>The addresses and couplings of a point, or null where it has none.</summary>
    public Point? HardwareOf(PointDefinition point) => Station?.Points.FirstOrDefault(hardware => hardware.Number == NumberOf(point.Label));

    public string AddressesOf(PointDefinition point) => Document.AddressesOf(point);

    public OccupancySection? FindStretch(int number) => Find(new StretchItem(number)) as OccupancySection;

    public LabelDefinition? FindLabel(int lineNumber) => Find(new LabelItem(lineNumber)) as LabelDefinition;

    public PlatformDefinition? FindPlatform(int lineNumber) => Find(new PlatformItem(lineNumber)) as PlatformDefinition;

    public int? LineNumberOf(object item) => _history?.Current.Reading.LineNumberOf(item);

    /// <summary>The line of the file an item is on, or null where it is not to be found.</summary>
    public (int Number, string Text)? LineOf(DesignItem item) =>
        Find(item) is { } found && LineNumberOf(found) is { } number ? (number, Document.LineAt(number)) : null;

    /// <summary>What a line of the file declares, where that can be selected.</summary>
    public DesignItem? ItemAtLine(int lineNumber) => Station is not { } station ? null :
        station.Topology.Signals.Where(signal => LineNumberOf(signal) == lineNumber).Select(signal => (DesignItem)new SignalItem(signal.Name))
        .Concat(station.Topology.Points.Where(point => LineNumberOf(point) == lineNumber).Select(point => new PointItem(point.Label)))
        .Concat(station.OccupancySections.Where(section => LineNumberOf(section) == lineNumber).Select(section => new StretchItem(section.Number)))
        .Concat(station.Topology.Labels.Where(label => LineNumberOf(label) == lineNumber).Select(_ => new LabelItem(lineNumber)))
        .Concat(station.Topology.Platforms.Where(platform => LineNumberOf(platform) == lineNumber).Select(_ => new PlatformItem(lineNumber)))
        .Concat(station.TrainRoutes.Where(route => LineNumberOf(route) == lineNumber).Select(route => new RouteItem(route.FromSignal, route.ToSignal)))
        .FirstOrDefault();

    /// <summary>The signals and points standing at a coordinate.</summary>
    public IReadOnlyList<DesignItem> ItemsAt(GridCoordinate coordinate) => Station is not { } station ? [] :
    [
        .. station.Topology.Signals.Where(signal => signal.Coordinate == coordinate).Select(signal => new SignalItem(signal.Name)),
        .. station.Topology.Points.Where(point => point.SwitchPoint == coordinate).Select(point => new PointItem(point.Label))
    ];

    /// <summary>The detection stretches running over a link, the shortest first.</summary>
    public IReadOnlyList<DesignItem> StretchesOver(TrackLink link) =>
        [.. StretchTracks.Where(track => track.Value.Links.Contains(link)).OrderBy(track => track.Value.Links.Count).ThenBy(track => track.Key).Select(track => new StretchItem(track.Key))];

    public StationEditRefusal? ChangeSignal(string name, Func<SignalDefinition, SignalDefinition> change)
    {
        if (FindSignal(name) is not { } signal) return StationEditRefusal.NotFound;
        var changed = change(signal);
        var refusal = Change(new SignalItem(name), document => document.Replace(signal, changed, HardwareOf(name)), ReadsAs(new SignalItem(name), changed));
        if (refusal is null && !changed.Type.IsBufferStop) (_placedType, _placedDrivesRight) = (changed.Type, changed.DrivesRight);
        return refusal;
    }

    /// <summary>Sets both addresses of a signal. A feedback address only means something beside an address to command.</summary>
    public StationEditRefusal? ChangeSignalAddresses(string name, string address, string feedbackAddress)
    {
        if (FindSignal(name) is not { } signal) return StationEditRefusal.NotFound;
        if (!TryParseAddress(address, out var command) || !TryParseAddress(feedbackAddress, out var feedback)) return StationEditRefusal.NotUnderstood;
        if (command is null && feedback is not null) return StationEditRefusal.AddressNeeded;
        return Change(new SignalItem(name), document => document.Replace(signal, signal, command is { } number ? new SignalHardware(name, number, feedback) : null));
    }

    public StationEditRefusal? RenumberSignal(string name, string number)
    {
        number = number.Trim();
        return Document.RefusalToRenumberSignal(name, number)
            ?? Change(new SignalItem(number), document => document.RenumberSignal(name, number));
    }

    public StationEditRefusal? ChangePoint(string label, Func<PointDefinition, PointDefinition> change) =>
        FindPoint(label) is { } point && change(point) is var changed
            ? Change(new PointItem(label), document => document.Replace(point, changed), ReadsAs(new PointItem(label), changed))
            : StationEditRefusal.NotFound;

    /// <summary>Gives a point the addresses written, in the notation of the station file.</summary>
    public StationEditRefusal? ChangePointAddresses(string label, string addresses)
    {
        if (FindPoint(label) is not { } point) return StationEditRefusal.NotFound;
        if (addresses.Contains('&', StringComparison.Ordinal) || addresses.Contains('@', StringComparison.Ordinal)) return StationEditRefusal.NotUnderstood;

        var isRemoved = string.IsNullOrWhiteSpace(addresses);
        if (isRemoved && HardwareOf(point)?.Slaves is { Count: > 0 }) return StationEditRefusal.AddressNeeded;

        // The parser passes over an address it does not understand, with a warning on the line.
        var line = LineNumberOf(point);
        var faults = FaultsIn(Document.Reading);
        return Change(new PointItem(label), document => document.ReplaceAddresses(point, addresses), reading =>
            FaultsIn(reading) <= faults && (isRemoved || reading.Data!.Points.Any(hardware => hardware.Number == NumberOf(label))));

        int FaultsIn(StationReading reading) => reading.Diagnostics.Count(diagnostic => diagnostic.LineNumber == line);
    }

    /// <summary>Couples other points to a point, each written as its number and position: <c>10+,9-</c>.</summary>
    public StationEditRefusal? ChangeCoupledPoints(string label, string whenStraight, string whenDiverging)
    {
        if (FindPoint(label) is not { } point) return StationEditRefusal.NotFound;
        if (CoupledPoints(PointPosition.Straight, whenStraight) is not { } straight
            || CoupledPoints(PointPosition.Diverging, whenDiverging) is not { } diverging) return StationEditRefusal.NotUnderstood;
        if (AddressesOf(point).Length == 0) return StationEditRefusal.AddressNeeded;
        return Change(new PointItem(label), document => document.ReplaceCoupledPoints(point, [.. straight, .. diverging]));
    }

    public StationEditRefusal? RenumberPoint(string label, string number)
    {
        if (!int.TryParse(number.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var to)) return StationEditRefusal.InvalidNumber;
        var from = NumberOf(label);
        var digits = label.TakeWhile(char.IsDigit).Count();
        return Document.RefusalToRenumberPoint(from, to)
            ?? Change(new PointItem($"{to}{label[digits..]}"), document => document.RenumberPoint(from, to));
    }

    public StationEditRefusal? ChangeLabel(int lineNumber, string text) =>
        FindLabel(lineNumber) is { } label && label with { Text = text.Trim() } is var changed
            ? Change(new LabelItem(lineNumber), document => document.Replace(label, changed), ReadsAs(new LabelItem(lineNumber), changed))
            : StationEditRefusal.NotFound;

    public StationEditRefusal? ChangePlatform(int lineNumber, PlatformSide side) =>
        FindPlatform(lineNumber) is { } platform
            ? Change(new PlatformItem(lineNumber), document => document.Replace(platform, platform with { Side = side }))
            : StationEditRefusal.NotFound;

    public StationEditRefusal? ChangeStretch(int number, string addresses, bool requiresManualRelease)
    {
        if (FindStretch(number) is not { } stretch) return StationEditRefusal.NotFound;

        List<int> parsed = [];
        foreach (var text in addresses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var address)) return StationEditRefusal.NotUnderstood;
            parsed.Add(address);
        }
        if (requiresManualRelease && parsed.Count == 0) return StationEditRefusal.AddressNeeded;
        return Change(new StretchItem(number), document =>
            document.Replace(stretch, new OccupancySection(number, stretch.From, stretch.To, parsed, requiresManualRelease)));
    }

    /// <summary>Turns a signal or point to face the other way. Nothing else has a direction.</summary>
    public StationEditRefusal? Reverse(DesignItem item) => item switch
    {
        SignalItem signal => ChangeSignal(signal.Name, definition => definition with { DrivesRight = !definition.DrivesRight }),
        PointItem point => ChangePoint(point.Label, definition => definition with
        {
            Direction = definition.Direction == DivergeDirection.Forward ? DivergeDirection.Backward : DivergeDirection.Forward
        }),
        StretchItem or LabelItem or PlatformItem or RouteItem => null
    };

    /// <summary>The lines of the file that name a signal, point or route other than to declare it.</summary>
    public IReadOnlyList<(int Number, string Text)> ReferencesTo(DesignItem item)
    {
        var lines = item switch
        {
            SignalItem signal => Document.LinesReferringToSignal(signal.Name),
            PointItem point => Document.LinesReferringToPoint(NumberOf(point.Label)),
            RouteItem route => Document.LinesReferringToRoute(route.FromSignal, route.ToSignal),
            StretchItem or LabelItem or PlatformItem => []
        };
        return [.. lines.Select(number => (number, Document.LineAt(number)))];
    }

    /// <summary>Deletes an item, and on request the routes naming it. Other lines naming it are left, and become problems.</summary>
    public StationEditRefusal? Delete(DesignItem item, bool withRoutes = false)
    {
        if (LineOf(item) is not { } line) return StationEditRefusal.NotFound;
        HashSet<int> lines = [line.Number];
        if (withRoutes)
        {
            var routes = Station!.TrainRoutes.Select(LineNumberOf).ToHashSet();
            lines.UnionWith(ReferencesTo(item).Select(reference => reference.Number).Where(number => routes.Contains(number)));
        }
        return Change(null, document => document.RemoveLines(lines));
    }

    /// <summary>Whether any of the lines naming an item is a route.</summary>
    public bool HasRoutes(DesignItem item)
    {
        var routes = Station?.TrainRoutes.Select(LineNumberOf).ToHashSet() ?? [];
        return ReferencesTo(item).Any(reference => routes.Contains(reference.Number));
    }

    /// <summary>
    /// Makes a change and selects the item it leaves. It is refused where the station cannot be
    /// read afterwards, where the item is lost, or where it did not turn out as asked.
    /// </summary>
    private StationEditRefusal? Change(DesignItem? selected, Func<StationDocument, StationDocument> edit, Func<StationReading, bool>? isAsAsked = null) =>
        ChangeAndFind(_ => selected, edit, isAsAsked);

    /// <param name="select">Names the item left by the change, where that is only known once it is made.</param>
    private StationEditRefusal? ChangeAndFind(Func<StationReading, DesignItem?> select, Func<StationDocument, StationDocument> edit, Func<StationReading, bool>? isAsAsked = null)
    {
        var edited = edit(Document);
        if (edited.Text == Document.Text) return null;

        var reading = edited.Reading;
        var selected = reading.Data is null ? null : select(reading);
        if (reading.Data is null
            || (selected is not null && Find(selected, reading) is null)
            || isAsAsked?.Invoke(reading) == false) return StationEditRefusal.NotUnderstood;

        HasLostExit = Document.LosesExitIn(edited);
        _history!.Change(edited);
        Selected = selected;
        return null;
    }

    /// <summary>Whether the file, read back, says what was meant. A character with a meaning of its own may make it say something else.</summary>
    private static Func<StationReading, bool> ReadsAs(DesignItem item, object expected) => reading => expected.Equals(Find(item, reading));

    private object? Find(DesignItem item) => _history is null ? null : Find(item, Document.Reading);

    private static object? Find(DesignItem item, StationReading reading) => reading.Data is not { } station ? null : item switch
    {
        SignalItem signal => station.Topology.Signals.FirstOrDefault(definition => definition.Name == signal.Name),
        PointItem point => station.Topology.Points.FirstOrDefault(definition => definition.Label == point.Label),
        StretchItem stretch => station.OccupancySections.FirstOrDefault(section => section.Number == stretch.Number),
        LabelItem label => station.Topology.Labels.FirstOrDefault(definition => reading.LineNumberOf(definition) == label.LineNumber),
        PlatformItem platform => station.Topology.Platforms.FirstOrDefault(definition => reading.LineNumberOf(definition) == platform.LineNumber),
        RouteItem route => station.TrainRoutes.FirstOrDefault(command => command.FromSignal == route.FromSignal && command.ToSignal == route.ToSignal)
    };

    private void KeepSelectionIfFound() => Select(Selected);

    private void Check()
    {
        if (_history is null || ReferenceEquals(_checkedDocument, _history.Current)) return;
        _checkedDocument = _history.Current;
        var reading = _checkedDocument.Reading;
        _stretchTracks = reading.Data is { } data ? data.Topology.MapOccupancySectionTracks(data.OccupancySections) : new Dictionary<int, OccupancySectionTrack>();
        _problems = [.. reading.Diagnostics, .. RouteProblems(reading)];
    }

    private static IEnumerable<StationDiagnostic> RouteProblems(StationReading reading)
    {
        // With a number used twice, which point or signal a route means cannot be told.
        if (reading.Data is not { } station || reading.Diagnostics.Any(d => d.Severity == StationDiagnosticSeverity.Error)) yield break;

        var consistency = new RouteConsistency(station.Topology, station.Points, NullLogger<TrainRouteValidator>.Instance);
        foreach (var (declared, (route, conflict)) in station.TrainRoutes.Zip(station.RoutesAsOperated()))
        {
            var name = $"{declared.FromSignal}-{declared.ToSignal}";
            var coordinate = station.Topology.Signals.FirstOrDefault(signal => signal.Name == declared.FromSignal.ToString(CultureInfo.InvariantCulture))?.Coordinate;
            var faults = consistency.ErrorsIn(route);
            if (conflict is not null) faults = [conflict, .. faults];
            foreach (var fault in faults)
                yield return new StationDiagnostic(StationDiagnosticSeverity.Warning, $"Route {name}: {fault}", reading.LineNumberOf(declared), coordinate);
        }
    }

    private static int NumberOf(string pointLabel) =>
        int.TryParse(pointLabel.AsSpan(0, pointLabel.TakeWhile(char.IsDigit).Count()), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static bool TryParseAddress(string text, out int? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) || number == 0) return false;
        address = number;
        return true;
    }

    private static List<SlaveCommand>? CoupledPoints(PointPosition whenMaster, string text)
    {
        List<SlaveCommand> coupled = [];
        foreach (var token in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var command = token.ToPointCommand();
            if (command.Number <= 0 || command.Position == PointPosition.Undefined || !command.IsOnRoute) return null;
            coupled.Add(new SlaveCommand(whenMaster, command.Number, command.Position));
        }
        return coupled;
    }
}
