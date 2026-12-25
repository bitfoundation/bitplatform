namespace Bit.BlazorUI;

public sealed partial class BitChartRenderer
{
    private bool IsVertical => _options.IndexAxis == BitChartIndexAxis.X;

    private void RenderCartesian(BitChartScene scene)
    {
        var area = ContentArea();

        // Identify which scale ids are x-axes (datasets' XAxisID plus the default "x").
        var xIds = new HashSet<string>(_data.Datasets.Select(d => string.IsNullOrEmpty(d.XAxisID) ? "x" : d.XAxisID)) { "x" };

        var indexScaleOpts = Scale("x");
        bool indexIsCategory = indexScaleOpts.Type == BitChartScaleType.Category;
        // Beside bars a category sits in the middle of its band rather than on its edge. It is decided once, here, for
        // everything that places an index - its tick, its bars' group, its points and the plugins' marks - so that none
        // of them can drift from the others.
        bool centered = HasBars();

        // Value (y) axes used by datasets.
        var leftAxes = new List<BitChartAxisScale>();
        var rightAxes = new List<BitChartAxisScale>();
        // Axes drawn at the other axis' zero line instead of along an edge. They cost no layout space,
        // which is exactly the point: they live inside the plot.
        var centerAxes = new List<BitChartAxisScale>();
        var valueScales = new Dictionary<string, BitChartAxisScale>();
        // The raw extent behind each axis, kept so the full range can be recomputed once the axes are
        // laid out - a zoomed axis is pinned to its zoom range and cannot report it itself.
        var dataExtents = new Dictionary<string, (double Min, double Max)>();

        foreach (var (id, so) in _scales)
        {
            if (xIds.Contains(id) || so.Type == BitChartScaleType.RadialLinear) continue;
            var (mn, mx) = ComputeValueExtent(id);
            dataExtents[id] = (mn, mx);
            var scale = new BitChartAxisScale(so, horizontal: !IsVertical) { Culture = Culture };
            scale.SetDataRange(mn, mx);
            if (so.Type != BitChartScaleType.Category && _state.AxisRanges.TryGetValue(id, out var ov))
            {
                scale.Forced = ov;
                scale.SetDataRange(mn, mx);
            }
            // Provisional pixel range spanning the content box: close enough to the final one that
            // tick-label measurement (and the fit-based tick limit) reserves the right amount of space.
            if (IsVertical) scale.SetPixelRange(area.Bottom, area.Top);
            else scale.SetPixelRange(area.Left, area.Right);
            valueScales[id] = scale;
            if (so.Reverse) scene.ReversedAxes.Add(id);
            if (so.Type != BitChartScaleType.Category) scene.ZoomableAxes.Add(id);
            if (!ScaleVisible(so)) continue;
            switch (PlacementOf(so, IsVertical ? BitPlacement.Left : BitPlacement.Bottom))
            {
                case BitPlacement.Right or BitPlacement.Top: rightAxes.Add(scale); break;
                case BitPlacement.Center: centerAxes.Add(scale); break;
                default: leftAxes.Add(scale); break;
            }
        }

        // X axes ("x" is the primary index scale; others are secondary, point-bound).
        var xScales = new Dictionary<string, BitChartAxisScale>();
        var bottomXAxes = new List<BitChartAxisScale>();
        var topXAxes = new List<BitChartAxisScale>();
        BitChartAxisScale indexScale = default!;

        foreach (var id in xIds.OrderBy(s => s == "x" ? 0 : 1))
        {
            var so = Scale(id);
            BitChartAxisScale xs;
            if (id == "x" && indexIsCategory)
            {
                xs = new BitChartAxisScale(so, horizontal: IsVertical, categories: _data.Labels) { Culture = Culture, IndexCentered = centered };
                dataExtents[id] = (0, Math.Max(0, _data.Labels.Count - 1));
                xs.SetDataRange(0, Math.Max(0, _data.Labels.Count - 1));
                if (_state.AxisRanges.TryGetValue("x", out var cov))
                {
                    xs.Forced = cov;
                    xs.SetDataRange(0, Math.Max(0, _data.Labels.Count - 1));
                }
            }
            else
            {
                var (mn, mx) = id == "x" ? ComputeIndexExtent() : ComputeXExtent(id);
                dataExtents[id] = (mn, mx);
                xs = new BitChartAxisScale(so, horizontal: IsVertical) { Culture = Culture };
                xs.SetDataRange(mn, mx);
                if (_state.AxisRanges.TryGetValue(id, out var ov))
                {
                    xs.Forced = ov;
                    xs.SetDataRange(mn, mx);
                }
            }
            if (IsVertical) xs.SetPixelRange(area.Left, area.Right);
            else xs.SetPixelRange(area.Top, area.Bottom);
            xScales[id] = xs;
            if (so.Reverse) scene.ReversedAxes.Add(id);
            scene.ZoomableAxes.Add(id);
            if (id == "x") indexScale = xs;
            if (ScaleVisible(so))
            {
                if (PlacementOf(so, BitPlacement.Bottom) == BitPlacement.Top) topXAxes.Add(xs);
                else bottomXAxes.Add(xs);
            }
        }

        // ---- Reserve space for axes ----
        // Which side an axis lives on follows the orientation, not the axis' role: with a vertical
        // index axis (horizontal bars) the categories run down the left edge and the values along the
        // bottom, so the reservations swap - a side axis needs label *width*, an edge axis needs
        // label *height*.
        double leftReserve = 0, rightReserve = 0, bottomReserve, topReserve;
        if (IsVertical)
        {
            leftReserve = leftAxes.Sum(ReserveAxisWidth);
            rightReserve = rightAxes.Sum(ReserveAxisWidth);

            // Auto-rotate category labels on the bottom (x) axis when they don't fit.
            bool rotates = indexIsCategory && ScaleVisible(indexScaleOpts) && indexScaleOpts.Ticks.Display;

            // The outer labels reach past the plot, further than the axes beside it do at times.
            SettleLabelRoom(bottomXAxes.Concat(topXAxes).ToList(), rotates ? RotateIndexLabels : null);

            void RotateIndexLabels()
            {
                // The labels were thinned for the steepest slant they might take. Once the rotation is decided they
                // are thinned again for it, over the plot's final width, so the height reserved below is measured on
                // the very labels drawn. Thinned harder, the ones left may lie flatter, or flat: the rotation is
                // decided again on them until it stops dropping.
                double avail = area.Width - leftReserve - rightReserve;
                double rotation = ComputeIndexLabelRotation(indexScale, avail);
                for (int pass = 0; ; pass++)
                {
                    indexScale.LabelRotation = rotation;
                    indexScale.SetPixelRange(area.Left + leftReserve, area.Right - rightReserve);
                    if (pass == 3) break;
                    double flatter = ComputeIndexLabelRotation(indexScale, avail);
                    if (flatter >= rotation - 1e-3) break;
                    rotation = flatter;
                }
            }

            bottomReserve = bottomXAxes.Sum(ReserveAxisHeight);
            topReserve = topXAxes.Sum(ReserveAxisHeight);
        }
        else
        {
            // "left"/"right" name the near/far edge, which here is the bottom and the top, so each
            // stack reserves height on its own side.
            bottomReserve = leftAxes.Sum(ReserveAxisHeight);
            topReserve = rightAxes.Sum(ReserveAxisHeight);

            // The category labels are thinned over the plot's final height before their width is reserved, so the
            // width is measured on the very labels drawn: thinned over the full height instead, a stride the shorter
            // plot changes could draw a label the reservation never measured.
            indexScale.SetPixelRange(area.Top + topReserve, area.Bottom - bottomReserve);
            leftReserve = ReserveAxisWidth(indexScale);

            // The value labels under (or over) the plot are centered on their ticks, the outer ones on its edges.
            SettleLabelRoom(leftAxes.Concat(rightAxes).Concat(centerAxes).ToList(), null);
        }

        var plot = new BitChartArea(area.Left + leftReserve, area.Top + topReserve, area.Right - rightReserve, area.Bottom - bottomReserve);

        // ---- Final pixel ranges ----
        if (IsVertical)
        {
            foreach (var s in xScales.Values) LayOutAcross(s, plot.Left, plot.Right);
            foreach (var s in valueScales.Values) s.SetPixelRange(plot.Bottom, plot.Top);
        }
        else
        {
            indexScale.SetPixelRange(plot.Top, plot.Bottom);
            foreach (var s in valueScales.Values) LayOutAcross(s, plot.Left, plot.Right);
        }

        // ---- Full (un-zoomed) ranges, for the zoom clamp ----
        // Recorded only now: building the ticks nice-rounds a linear axis outwards, so anything read
        // off a scale before it is laid out is narrower than what the axis displays - and clamping a
        // gesture to that would snap the first zoom-out inside the visible range with no way back.
        foreach (var (id, s) in xScales) RecordDataRange(id, s);
        foreach (var (id, s) in valueScales) RecordDataRange(id, s);

        // ---- Grid + axes ----
        DrawGrid(scene, plot, indexScale, centered, leftAxes, rightAxes, centerAxes);

        // Secondary x axes (display only; stacked outside the plot, no chart-area grid).
        if (IsVertical)
        {
            double belowOffset = ReserveAxisHeight(indexScale);
            foreach (var xs in bottomXAxes)
            {
                if (ReferenceEquals(xs, indexScale)) continue;
                DrawSecondaryXAxis(scene, plot, xs, plot.Bottom + belowOffset, atBottom: true);
                belowOffset += ReserveAxisHeight(xs);
            }
            double aboveOffset = 0;
            foreach (var xs in topXAxes)
            {
                if (ReferenceEquals(xs, indexScale)) continue;
                aboveOffset += ReserveAxisHeight(xs);
                DrawSecondaryXAxis(scene, plot, xs, plot.Top - aboveOffset, atBottom: false);
            }
        }

        scene.PlotArea = plot;

        scene.AxisRanges["x"] = (indexScale.Min, indexScale.Max);
        foreach (var (id, s) in xScales)
        {
            scene.AxisRanges[id] = (s.Min, s.Max);
            // An index axis always starts at the near pixel: left of a vertical chart, top of a horizontal one.
            scene.AxisOrientations[id] = (IsVertical, false);
        }
        foreach (var (id, s) in valueScales)
        {
            scene.AxisRanges[id] = (s.Min, s.Max);
            // A vertical value axis is the one drawn bottom-up, so its minimum sits at the far pixel.
            scene.AxisOrientations[id] = (!IsVertical, IsVertical);
        }

        var ctx = new BitChartPluginContext
        {
            Scene = scene,
            Config = _config,
            Plot = plot,
            IsCartesian = true,
            IndexScale = indexScale,
            ValueScales = valueScales,
            HiddenDatasets = _state.HiddenDatasets,
            IndexIsCategory = indexIsCategory,
            IndexCentered = centered
        };
        scene.PluginContext = ctx;
        foreach (var plugin in _options.Plugins.Custom) plugin.BeforeDatasetsDraw(ctx);

        // A zoomed axis is pinned to its zoom range, so its full range is read off a scratch scale
        // laid out exactly as it is but without the zoom. A category axis is never rounded, so its
        // extent is already the answer.
        void RecordDataRange(string id, BitChartAxisScale s)
        {
            if (s.Forced is null) { scene.DataRanges[id] = (s.Min, s.Max); return; }
            if (s.Type == BitChartScaleType.Category) { scene.DataRanges[id] = dataExtents[id]; return; }
            var probe = Unzoomed(s);
            scene.DataRanges[id] = (probe.Min, probe.Max);
        }

        BitChartAxisScale Unzoomed(BitChartAxisScale s)
        {
            var ext = ExtentOf(s);
            var probe = new BitChartAxisScale(s.Options, s.Horizontal) { Culture = Culture };
            probe.SetDataRange(ext.Min, ext.Max);
            probe.SetPixelRange(s.PixelStart, s.PixelEnd);
            return probe;
        }

        (double Min, double Max) ExtentOf(BitChartAxisScale s)
            => dataExtents[xScales.Concat(valueScales).First(kv => ReferenceEquals(kv.Value, s)).Key];

        // Lays a horizontal axis out over a width. Building the ticks rounds the range of a numeric axis outwards, so it
        // starts over from its data every time: the ticks depend on the width alone, never on the widths tried before it.
        void LayOutAcross(BitChartAxisScale s, double from, double to)
        {
            var ext = ExtentOf(s);
            s.SetDataRange(ext.Min, ext.Max);
            s.SetPixelRange(from, to);
        }

        // Widens the room beside the plot to what the labels of its horizontal axes need. That room narrows the plot,
        // which can slant the labels or space the ticks differently, and other labels reach elsewhere: the two are
        // settled in turns, until the labels measured are the ones drawn. What was measured only grows, so this ends.
        void SettleLabelRoom(List<BitChartAxisScale> axes, Action? rotateIndexLabels)
        {
            double axisLeft = leftReserve, axisRight = rightReserve;
            var room = new LabelRoom(axisLeft, axisRight, 0);
            for (int pass = 0; pass < 12; pass++)
            {
                foreach (var axis in axes)
                    if (axis.Type != BitChartScaleType.Category) LayOutAcross(axis, area.Left + leftReserve, area.Right - rightReserve);
                rotateIndexLabels?.Invoke();

                room = MeasureLabelRoom(axes, Unzoomed, indexScale, centered, area.Width, room);

                // Where the chart is too narrow for its two outer labels side by side, the room gives way before they are
                // drawn over each other: they run out of the chart by what is missing instead.
                double extraLeft = room.Left - axisLeft, extraRight = room.Right - axisRight, extra = extraLeft + extraRight;
                double keep = extra <= 0 ? 1 : Math.Clamp((area.Width - axisLeft - axisRight - room.Plot) / extra, 0, 1);
                double left = axisLeft + extraLeft * keep, right = axisRight + extraRight * keep;
                if (Math.Abs(left - leftReserve) <= 1e-3 && Math.Abs(right - rightReserve) <= 1e-3) break;
                (leftReserve, rightReserve) = (left, right);
            }
        }

        BitChartAxisScale XScaleFor(BitChartDataset ds)
            => xScales.TryGetValue(string.IsNullOrEmpty(ds.XAxisID) ? "x" : ds.XAxisID, out var s) ? s : indexScale;

        BitChartAxisScale ValueScaleFor(BitChartDataset ds)
            => valueScales.TryGetValue(ds.YAxisID, out var vs) ? vs : valueScales.Values.First();

        // ---- Datasets (respect Order) ----
        var ordered = _data.Datasets
            .Select((d, i) => (d, i))
            .OrderBy(t => t.d.Order)
            .ToList();

        // Bars first (so lines/points draw on top), grouped/stacked layout.
        var barItems = ordered.Where(t => EffectiveType(t.d) == BitChartType.Bar && !IsHidden(t.i, t.d)).ToList();
        DrawBars(scene, plot, indexScale, valueScales, barItems, centered);
        scene.HasBars = barItems.Count > 0;
        scene.HorizontalBars = !IsVertical;

        // Stacked line datasets are drawn together (cumulative areas).
        var stackedLines = ordered
            .Where(t => EffectiveType(t.d) == BitChartType.Line && !IsHidden(t.i, t.d)
                        && valueScales.TryGetValue(t.d.YAxisID, out var sc) && sc.Options.Stacked
                        && t.d.Points is null)
            .ToList();
        if (stackedLines.Count > 0)
            DrawStackedAreas(scene, plot, indexScale, valueScales, stackedLines, indexIsCategory, centered);
        var stackedSet = stackedLines.Select(t => t.i).ToHashSet();

        foreach (var (ds, i) in ordered)
        {
            if (IsHidden(i, ds)) continue;
            var type = EffectiveType(ds);
            var vScale = ValueScaleFor(ds);
            var xScale = XScaleFor(ds);
            switch (type)
            {
                case BitChartType.Line when !stackedSet.Contains(i):
                    DrawLine(scene, plot, xScale, vScale, ds, i, indexIsCategory, centered, ctx);
                    break;
                case BitChartType.Scatter:
                    DrawScatter(scene, plot, xScale, vScale, ds, i, bubble: false);
                    break;
                case BitChartType.Bubble:
                    DrawScatter(scene, plot, xScale, vScale, ds, i, bubble: true);
                    break;
            }
        }

        BuildHitBands(scene, plot);

        foreach (var plugin in _options.Plugins.Custom) plugin.AfterDatasetsDraw(ctx);
    }

    /// <summary>
    /// Builds the invisible per-index hit areas that make hovering work anywhere inside the plot.
    /// Skipped when the interaction is configured to require an intersection with a real element.
    /// </summary>
    private void BuildHitBands(BitChartScene scene, BitChartArea plot)
    {
        if (EffectiveIntersect() || scene.Elements.Count == 0) return;

        // Bands map one index to one slice of the plot, which only makes sense when the datasets share
        // that index. Scatter/bubble points are placed by their own x value, so they keep pure
        // nearest-element hovering instead.
        bool indexAligned = _data.Datasets
            .Where((d, i) => !IsHidden(i, d))
            .All(d => EffectiveType(d) is BitChartType.Bar or BitChartType.Line);
        if (!indexAligned) return;

        // One band per distinct index, centered on the place every element of that index shares along the axis
        // (BitChartDataElement.IndexPosition) rather than on where each is drawn, which a bar's slot beside its index -
        // or the fuller of two stacks - would pull off the tick the crosshair marks. The places are summed and counted
        // rather than averaged pair by pair, which would weight the last element of an index far more heavily than the
        // first wherever they differ: between points placed by their own x.
        var sums = new Dictionary<int, (double Sum, int Count)>();
        foreach (var el in scene.Elements)
        {
            double c = el.IndexPosition;
            var (sum, n) = sums.GetValueOrDefault(el.DataIndex);
            sums[el.DataIndex] = (sum + c, n + 1);
        }
        if (sums.Count is 0 or > 1000) return;

        var ordered = sums.Select(kv => new KeyValuePair<int, double>(kv.Key, kv.Value.Sum / kv.Value.Count))
                          .OrderBy(kv => kv.Value).ToList();
        double lo = IsVertical ? plot.Left : plot.Top;
        double hi = IsVertical ? plot.Right : plot.Bottom;

        for (int k = 0; k < ordered.Count; k++)
        {
            double c = ordered[k].Value;
            double prev = k > 0 ? ordered[k - 1].Value : lo - (c - lo);
            double next = k < ordered.Count - 1 ? ordered[k + 1].Value : hi + (hi - c);
            double start = Math.Max(lo, (prev + c) / 2);
            double end = Math.Min(hi, (c + next) / 2);
            if (end <= start) continue;

            scene.HitBands.Add(IsVertical
                ? new BitChartHitBand { X = start, Y = plot.Top, Width = end - start, Height = plot.Height, DataIndex = ordered[k].Key }
                : new BitChartHitBand { X = plot.Left, Y = start, Width = plot.Width, Height = end - start, DataIndex = ordered[k].Key });
        }
    }

    /// <summary>The interaction mode in effect for hover/tooltip (the tooltip may override the global one).</summary>
    internal BitChartInteractionMode EffectiveMode()
        => _options.Plugins.Tooltip.Mode ?? _options.Interaction.Mode;

    /// <summary>Whether the pointer must intersect an element for it to activate.</summary>
    internal bool EffectiveIntersect()
        => _options.Plugins.Tooltip.Intersect ?? _options.Interaction.Intersect;

    private BitChartType EffectiveType(BitChartDataset ds) => ds.Type ?? _config.Type;
    private bool IsHidden(int i, BitChartDataset ds) => ds.Hidden || _state.IsDatasetHidden(i);

    /// <summary>The height an axis drawn along the top or bottom edge needs for its ticks and title.</summary>
    private double ReserveAxisHeight(BitChartAxisScale scale)
    {
        // Memoized for the same two reasons ReserveAxisWidth is: the label measuring is repeated on
        // every later call, and the drawing code has to place the axis at exactly the height the
        // layout reserved for it, even though the tick set is rebuilt once the plot area is known.
        if (_heightReserve.TryGetValue(scale, out var cached)) return cached;

        var o = scale.Options;
        if (!ScaleVisible(o)) return _heightReserve[scale] = 0;
        double h = 0;
        if (o.Grid.DrawTicks) h += o.Grid.TickLength;
        if (o.Ticks.Display)
        {
            double rot = Math.Abs(SlantOf(scale.LabelRotation));
            if (rot < 1e-3)
            {
                h += o.Ticks.Font.LineHeightPx + o.Ticks.Padding;
            }
            else
            {
                double maxLabel = 0;
                foreach (var t in scale.Ticks)
                    maxLabel = Math.Max(maxLabel, BitChartTextMeasure.Width(t.Label, o.Ticks.Font.Size, o.Ticks.Font.Weight));
                double rad = rot * Math.PI / 180;
                h += maxLabel * Math.Sin(rad) + o.Ticks.Font.Size * Math.Cos(rad) + o.Ticks.Padding;
            }
        }
        if (o.Title.Display) h += o.Title.Font.LineHeightPx + o.Title.Padding.Vertical;
        _heightReserve[scale] = h;
        return h;
    }

    private readonly Dictionary<BitChartAxisScale, double> _heightReserve = new();

    /// <summary>
    /// The SVG angle a label rotation is drawn at. A turned label ends at its tick, so it has to rise towards the tick to
    /// hang below the axis: turned clockwise it would start above the axis, over the plot. Neither the sign of an
    /// explicit rotation nor how far it turns changes that: only the slant of the line it lays the text along counts, which
    /// repeats every half turn and is 90 degrees at the steepest.
    /// </summary>
    private static double SlantOf(double rotation) => -Math.Abs(Math.IEEERemainder(rotation, 180));

    /// <summary>Computes an auto label rotation (degrees) so category labels fit their band width.</summary>
    private static double ComputeIndexLabelRotation(BitChartAxisScale scale, double availWidth)
    {
        var tk = scale.Options.Ticks;
        if (Math.Abs(tk.Rotation) > 1e-3) return tk.Rotation;     // explicit rotation wins
        if (tk.MaxRotation <= 0 || scale.Ticks.Count == 0) return 0;

        // Only the ticks that draw a label share the width: a tick whose label a callback blanked out takes none, and
        // counting it would narrow the band and slant labels that do not collide.
        double maxLabel = 0;
        int labelled = 0;
        foreach (var t in scale.Ticks)
        {
            if (t.Minor || string.IsNullOrEmpty(t.Label)) continue;
            labelled++;
            maxLabel = Math.Max(maxLabel, BitChartTextMeasure.Width(t.Label, tk.Font.Size, tk.Font.Weight));
        }
        if (maxLabel <= 0) return 0;

        double band = availWidth / Math.Max(1, labelled);
        // Labels that fit still honour MinRotation, which is how a caller asks for slanted labels
        // unconditionally rather than only once they collide.
        if (maxLabel <= band * 0.95) return Math.Clamp(tk.MinRotation, 0, tk.MaxRotation);

        // Rotate just enough so the horizontal footprint fits the band, clamped to limits.
        double ratio = Math.Clamp(band / maxLabel, -1, 1);
        double needed = Math.Acos(ratio) * 180 / Math.PI;
        return Math.Clamp(needed, Math.Max(tk.MinRotation, 1), tk.MaxRotation);
    }

    /// <summary>The width an axis drawn along the left or right edge needs for its ticks and title.</summary>
    private double ReserveAxisWidth(BitChartAxisScale scale)
    {
        // Memoized per render, for two reasons: measuring every tick label of every axis again on each
        // of the later calls adds up, and the drawing code must place the axis using exactly the width
        // that was reserved for it - even though the tick set is rebuilt once the plot area is known.
        if (_widthReserve.TryGetValue(scale, out var cached)) return cached;

        var o = scale.Options;
        double w;
        if (!ScaleVisible(o))
        {
            w = 0;
        }
        else
        {
            double maxLabel = 0;
            if (o.Ticks.Display && !o.Ticks.Mirror)
                foreach (var t in scale.Ticks)
                    maxLabel = Math.Max(maxLabel, EstimateTextWidth(t.Label, o.Ticks.Font.Size));
            w = maxLabel + o.Ticks.Padding;
            if (o.Grid.DrawTicks) w += o.Grid.TickLength;
            if (o.Title.Display) w += o.Title.Font.LineHeightPx + o.Title.Padding.Horizontal;
            w += 2;
        }
        _widthReserve[scale] = w;
        return w;
    }

    private readonly Dictionary<BitChartAxisScale, double> _widthReserve = new();

    /// <summary>The room the labels of the horizontal axes need: on each side of the plot, and the least width of the plot itself.</summary>
    private readonly record struct LabelRoom(double Left, double Right, double Plot);

    /// <summary>
    /// Widens the room left on each side of the plot to what the labels of its horizontal axes need: a label at an edge
    /// of the plot is centered on it, so half of it reaches past, over the axis drawn there or into the room kept here.
    /// </summary>
    /// <remarks>
    /// The room of an axis that can be zoomed does not follow the labels it happens to show, which would move the plot
    /// under the pointer with every step of a zoom or a pan: zoomed or not, it is kept for the widest label the axis can
    /// come to show, at the closest it can come to either edge.
    /// </remarks>
    private LabelRoom MeasureLabelRoom(List<BitChartAxisScale> axes, Func<BitChartAxisScale, BitChartAxisScale> unzoomed,
        BitChartAxisScale indexScale, bool centered, double width, LabelRoom room)
    {
        var (left, right, plot) = room;
        // Labels too long for the chart still run out of it rather than squeeze the plot away.
        double most = width / 4;
        foreach (var axis in axes)
        {
            double length = axis.PixelEnd - axis.PixelStart;
            if (!ScaleVisible(axis.Options) || !axis.Options.Ticks.Display || length <= 0) continue;

            bool isIndex = ReferenceEquals(axis, indexScale);
            bool isCategory = isIndex && axis.Type == BitChartScaleType.Category;
            bool secondary = IsVertical && !isIndex;
            var font = axis.Options.Ticks.Font;
            double gap = font.Size * 0.5;

            if (CanZoomAcross(axis, isIndex))
            {
                double widest = isCategory ? WidestCategoryLabel(axis, width) : unzoomed(axis).WidestZoomedLabel(_options.Zoom.MinRangeFraction);
                // The labels drawn now are measured as well, for a range past the data or a label the samples missed.
                foreach (var tick in axis.Ticks)
                    if (!tick.Minor) widest = Math.Max(widest, BitChartTextMeasure.Width(tick.Label, font.Size, font.Weight));
                if (widest <= 0) continue;

                // In the middle of its band, the closest a label comes to an edge is half a band, and the bands are at
                // their narrowest with every category in view. A category alone stands in the middle of the plot.
                int count = _data.Labels.Count;
                double edge = !isCategory ? 0 : count <= 1 ? 0.5 : centered || axis.Options.Offset ? 0.5 / count : 0;

                double before = double.NegativeInfinity, after = double.NegativeInfinity;
                bool flat = true;
                foreach (double rotation in isCategory ? PossibleRotations(axis.Options.Ticks) : [0])
                {
                    flat &= Math.Abs(rotation) <= 1e-3;
                    var reach = LabelReach(axis, widest, rotation, secondary);
                    (before, after) = (Math.Max(before, reach.Before), Math.Max(after, reach.After));
                }
                Fit(edge, before, after);
                Fit(1 - edge, before, after);
                if (flat && edge < 0.5) plot = Math.Max(plot, (after + before + gap) / (1 - 2 * edge));
                continue;
            }

            (double At, double Before, double After)? first = null, last = null;
            foreach (var tick in axis.Ticks)
            {
                if (tick.Minor || string.IsNullOrEmpty(tick.Label)) continue;
                double px = isCategory ? axis.PixelForIndex((int)tick.Value, centered) : tick.Pixel;
                // Where along the plot the tick stands, which holds however wide the plot ends up.
                double at = (px - axis.PixelStart) / length;
                if (at < -1e-6 || at > 1 + 1e-6) continue;
                var (before, after) = LabelReach(axis, BitChartTextMeasure.Width(tick.Label, font.Size, font.Weight), axis.LabelRotation, secondary);
                Fit(at, before, after);
                if (first is null || at < first.Value.At) first = (at, before, after);
                if (last is null || at > last.Value.At) last = (at, before, after);
            }
            // Turned labels clear each other across their lines, which the thinning sees to.
            if (Math.Abs(SlantOf(axis.LabelRotation)) <= 1e-3 && first is { } f && last is { } l && l.At - f.At > 1e-6)
                plot = Math.Max(plot, (f.After + l.Before + gap) / (l.At - f.At));

            // The room each side needs for the label to end at the chart's edge, given the room on the other side. A label
            // wider than the chart runs out of it whatever the room, so only the side it is nearer to makes any for it.
            void Fit(double at, double before, double after)
            {
                bool fits = before + after <= width;
                if (at < 0.5 || (fits && at < 1)) left = Math.Max(left, Math.Min(most, (before - at * (width - right)) / (1 - at)));
                if (at > 0.5 || (fits && at > 0)) right = Math.Max(right, Math.Min(most, (after - (1 - at) * (width - left)) / at));
            }
        }
        return new(left, right, plot);
    }

    /// <summary>Whether a horizontal axis is zoomed, or the chart's own gestures can zoom it.</summary>
    private bool CanZoomAcross(BitChartAxisScale axis, bool isIndex)
        => axis.Forced is not null
           || (_options.Zoom.Enabled && _options.Zoom.Mode != BitChartZoomMode.Y && (isIndex || axis.Type != BitChartScaleType.Category));

    /// <summary>The widest label of the whole category list, the ones a callback writes included.</summary>
    private double WidestCategoryLabel(BitChartAxisScale axis, double width)
    {
        var tk = axis.Options.Ticks;
        return tk.Callback is { } callback
            ? CallbackWidths.Widest(_data.Labels, callback, axis.MostCategoryLabels(width), tk.Font.Size, tk.Font.Weight)
            : BitChartCategoryWidths.Widest(_data.Labels, tk.Font.Size, tk.Font.Weight);
    }

    /// <summary>
    /// The rotations between which <see cref="ComputeIndexLabelRotation"/> turns the category labels, as the labels in
    /// view change with a zoom. A label reaches the furthest at one of them: the flatter it is turned the further its
    /// text runs, the steeper the further its line leans.
    /// </summary>
    private static double[] PossibleRotations(BitChartTickOptions tk)
    {
        if (Math.Abs(tk.Rotation) > 1e-3) return [tk.Rotation];
        if (tk.MaxRotation <= 0) return [0];
        double least = Math.Clamp(tk.MinRotation, 0, tk.MaxRotation);
        return least > 1e-3 ? [least, tk.MaxRotation] : [0, Math.Min(1, tk.MaxRotation), tk.MaxRotation];
    }

    /// <summary>How far a label <paramref name="w"/> wide reaches to the left and to the right of its tick on a horizontal axis, as it is drawn.</summary>
    private (double Before, double After) LabelReach(BitChartAxisScale axis, double w, double rotation, bool secondary)
    {
        var tk = axis.Options.Ticks;
        // A secondary x axis centers its labels whatever its options say (DrawSecondaryXAxis).
        if (secondary) return (w / 2, w / 2);

        double before, after, slant = SlantOf(rotation);
        if (Math.Abs(slant) > 1e-3)
        {
            // A turned label ends at its tick, and its line leans over to the side it is turned to.
            double rad = slant * Math.PI / 180;
            double run = w * Math.Cos(rad), lean = tk.Font.Size * Math.Sin(rad);
            before = Math.Max(run, 0) + Math.Max(-lean, 0);
            after = Math.Max(-run, 0) + Math.Max(lean, 0);
        }
        else
        {
            after = tk.Align switch
            {
                BitPlacement.Start => Rtl ? 0 : w,
                BitPlacement.End => Rtl ? w : 0,
                _ => w / 2
            };
            before = w - after;
        }
        return (before - TickLabelOffset(tk), after + TickLabelOffset(tk));
    }

    // ---- extents ----

    /// <summary>
    /// The stack bucket a dataset belongs to. It has to match how the drawing code groups: bars stack
    /// among bars (DrawBars) and lines among lines (DrawStackedAreas), each within its own Stack id.
    /// </summary>
    private string StackKey(BitChartDataset ds)
        => (EffectiveType(ds) == BitChartType.Bar ? "bar:" : "line:") + (ds.Stack ?? "default");

    /// <summary>
    /// The extent of a percentage-stacked axis. Each category is normalized against the sum of the
    /// absolute values in it, so the positive share of a category can never exceed 100 and its negative
    /// share can never fall below -100. Taking a flat 0..100 would clip every negative contribution out
    /// of the plot, so the real shares are measured and the axis is sized to what is actually drawn.
    /// </summary>
    private (double, double) ComputePercentStackExtent(string axisId)
    {
        var totals = new Dictionary<(string stack, int index), double>();
        var shares = new Dictionary<(string stack, int index, int sign), double>();

        for (int d = 0; d < _data.Datasets.Count; d++)
        {
            var ds = _data.Datasets[d];
            if (ds.YAxisID != axisId || IsHidden(d, ds)) continue;
            string key = StackKey(ds);
            for (int i = 0; i < ds.Data.Count; i++)
            {
                if (ds.Data[i] is not { } v) continue;
                totals[(key, i)] = totals.GetValueOrDefault((key, i), 0) + Math.Abs(v);
                int sign = v >= 0 ? 1 : -1;
                shares[(key, i, sign)] = shares.GetValueOrDefault((key, i, sign), 0) + v;
            }
        }

        double min = 0, max = 0;
        foreach (var ((stack, index, _), sum) in shares)
        {
            double total = totals.GetValueOrDefault((stack, index), 0);
            if (total <= 0) continue;
            double pct = sum / total * 100;
            min = Math.Min(min, pct);
            max = Math.Max(max, pct);
        }

        // Nothing (or nothing but zeroes) to measure: keep the classic full-height 0..100 axis.
        if (min == 0 && max == 0) return (0, 100);
        return (min, max);
    }

    private (double, double) ComputeValueExtent(string axisId)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        var scaleOpts = Scale(axisId);

        if (scaleOpts.Stacked && scaleOpts.Stacked100)
            return ComputePercentStackExtent(axisId);

        if (scaleOpts.Stacked)
        {
            // Sums are tracked per (stack group, index, sign) so two independent stacks standing side by
            // side do not add up into one oversized range.
            var sums = new Dictionary<(string stack, int index, int sign), double>();
            for (int d = 0; d < _data.Datasets.Count; d++)
            {
                var ds = _data.Datasets[d];
                if (ds.YAxisID != axisId || IsHidden(d, ds)) continue;
                string key = StackKey(ds);
                for (int i = 0; i < ds.Data.Count; i++)
                {
                    if (ds.Data[i] is not { } v) continue;
                    int sign = v >= 0 ? 1 : -1;
                    sums[(key, i, sign)] = sums.GetValueOrDefault((key, i, sign), 0) + v;
                }
            }
            foreach (var v in sums.Values) { min = Math.Min(min, v); max = Math.Max(max, v); }
            if (sums.Count > 0) { min = Math.Min(min, 0); max = Math.Max(max, 0); }

            // Floating bars / point datasets on a stacked axis still contribute their own extent.
            for (int d = 0; d < _data.Datasets.Count; d++)
            {
                var ds = _data.Datasets[d];
                if (ds.YAxisID != axisId || IsHidden(d, ds)) continue;
                if (ds.RangeData is { } ranges)
                    foreach (var r in ranges)
                        if (r is { } rr) { min = Math.Min(min, Math.Min(rr.Low, rr.High)); max = Math.Max(max, Math.Max(rr.Low, rr.High)); }
                if (ds.Points is { } pts)
                    foreach (var p in pts) { min = Math.Min(min, p.Y); max = Math.Max(max, p.Y); }
            }
        }
        else
        {
            for (int d = 0; d < _data.Datasets.Count; d++)
            {
                var ds = _data.Datasets[d];
                if (ds.YAxisID != axisId || IsHidden(d, ds)) continue;
                if (ds.RangeData is { } ranges)
                    foreach (var r in ranges)
                        if (r is { } rr) { min = Math.Min(min, Math.Min(rr.Low, rr.High)); max = Math.Max(max, Math.Max(rr.Low, rr.High)); }
                if (ds.Points is { } pts)
                    foreach (var p in pts) { min = Math.Min(min, p.Y); max = Math.Max(max, p.Y); }
                else
                    foreach (var v in ds.Data) if (v is { } val) { min = Math.Min(min, val); max = Math.Max(max, val); }
                if (ds.Base is { } b) { min = Math.Min(min, b); max = Math.Max(max, b); }
            }
        }

        if (double.IsInfinity(min)) { min = 0; max = 1; }
        return (min, max);
    }

    private (double, double) ComputeIndexExtent()
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        for (int d = 0; d < _data.Datasets.Count; d++)
        {
            var ds = _data.Datasets[d];
            if (IsHidden(d, ds)) continue;
            if (ds.Points is { } pts)
                foreach (var p in pts) { min = Math.Min(min, p.X); max = Math.Max(max, p.X); }
            // A value dataset on a numeric index axis is laid out by its index, so that is its extent.
            // Without this it would contribute nothing and the axis would fall back to a bare 0..1.
            else if (ds.Data.Count > 0) { min = Math.Min(min, 0); max = Math.Max(max, ds.Data.Count - 1); }
        }
        if (double.IsInfinity(min)) { min = 0; max = 1; }
        return (min, max);
    }

    /// <summary>Computes the x-value extent for datasets bound to a specific (secondary) x axis.</summary>
    private (double, double) ComputeXExtent(string axisId)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        for (int d = 0; d < _data.Datasets.Count; d++)
        {
            var ds = _data.Datasets[d];
            if (IsHidden(d, ds) || (string.IsNullOrEmpty(ds.XAxisID) ? "x" : ds.XAxisID) != axisId) continue;
            if (ds.Points is { } pts)
                foreach (var p in pts) { min = Math.Min(min, p.X); max = Math.Max(max, p.X); }
            else
                for (int i = 0; i < ds.Data.Count; i++) { min = Math.Min(min, i); max = Math.Max(max, i); }
        }
        if (double.IsInfinity(min)) { min = 0; max = 1; }
        return (min, max);
    }
}
