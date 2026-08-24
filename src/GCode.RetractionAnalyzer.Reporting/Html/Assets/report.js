(() => {
  "use strict";

  const dataElement = document.getElementById("report-data");
  const report = JSON.parse(dataElement.textContent);
  const tooltip = document.getElementById("chart-tooltip");
  const hitMaps = new WeakMap();
  const keyboardIndexes = new WeakMap();
  const layerValues = report.retractionsPerLayer.points.map(point => point.layer);
  const state = {
    minLayer: layerValues.length ? Math.min(...layerValues) : null,
    maxLayer: layerValues.length ? Math.max(...layerValues) : null,
    frequencyWindow: 1,
    spatialFilter: "all"
  };

  const number = new Intl.NumberFormat(undefined, { maximumFractionDigits: 3 });
  const integer = new Intl.NumberFormat(undefined, { maximumFractionDigits: 0 });
  const percent = new Intl.NumberFormat(undefined, { style: "percent", maximumFractionDigits: 1 });

  function element(tag, text, className) {
    const node = document.createElement(tag);
    if (text !== undefined && text !== null) node.textContent = text;
    if (className) node.className = className;
    return node;
  }

  function format(value, unit = "") {
    if (value === null || value === undefined || Number.isNaN(value)) return "n/a";
    return `${number.format(value)}${unit}`;
  }

  function renderKpis() {
    const kpis = report.kpis;
    const cards = [
      ["Completed retractions", integer.format(kpis.completedRetractions)],
      ["Retractions / printed m", format(kpis.retractionsPerPrintedMeter)],
      ["Short-travel ratio", percent.format(kpis.shortTravelRatio)],
      ["Peak frequency (1 s)", format(kpis.peakOneSecondFrequency, "/s")],
      ["Median retract distance", format(kpis.medianRetractionDistance, " mm")],
      ["Median protected travel", format(kpis.medianProtectedTravel, " mm")],
      ["Reciprocating-motion ratio", format(kpis.reciprocatingMovementRatio)],
      ["Worst layer", kpis.worstLayer === null ? "n/a" : `${kpis.worstLayer} · ${integer.format(kpis.worstLayerRetractions)} retracts`]
    ];
    const grid = document.getElementById("kpi-grid");
    for (const [label, value] of cards) {
      const card = element("article", null, "kpi-card");
      card.append(element("span", label, "label"), element("strong", value, "value"));
      grid.append(card);
    }
  }

  function regionText(region) {
    if (!region) return "No exact region available";
    const parts = [];
    if (region.minimumLayer !== null) parts.push(`layers ${region.minimumLayer}–${region.maximumLayer ?? region.minimumLayer}`);
    if (region.startSeconds !== null) parts.push(`${number.format(region.startSeconds)}–${number.format(region.endSeconds ?? region.startSeconds)} s`);
    if (region.minimumX !== null) parts.push(`XY ${number.format(region.minimumX)}, ${number.format(region.minimumY)} to ${number.format(region.maximumX)}, ${number.format(region.maximumY)}`);
    return parts.length ? parts.join(" · ") : "No exact region available";
  }

  function renderFindings() {
    const container = document.getElementById("findings");
    if (!report.findings.length) {
      container.append(element("p", "No findings were emitted for this toolpath.", "callout"));
      return;
    }

    for (const finding of report.findings) {
      const card = element("details", null, "finding");
      card.dataset.severity = finding.severity;
      card.append(element("summary", `[${finding.code}] ${finding.severity} — ${finding.title}`));
      const body = element("div", null, "finding-body");
      body.append(element("p", finding.interpretation));
      body.append(element("p", `${regionText(finding.region)} · ${finding.confidenceAndCaveats}`, "finding-meta"));
      const evidence = element("ul", null, "evidence");
      for (const item of finding.evidence) evidence.append(element("li", `${item.name}: ${number.format(item.value)}`));
      body.append(evidence);

      if (finding.region && finding.region.minimumLayer !== null) {
        const focus = element("button", "Focus charts on this layer range", "region-button");
        focus.type = "button";
        focus.addEventListener("click", () => {
          setLayerRange(finding.region.minimumLayer, finding.region.maximumLayer ?? finding.region.minimumLayer);
          document.getElementById("layer-chart").focus();
        });
        body.append(focus);
      }

      for (const id of finding.recommendationIds) {
        const recommendation = report.recommendations.find(item => item.id === id);
        if (!recommendation) continue;
        const experiment = element("div", null, `experiment${recommendation.isSuppressed ? " suppressed" : ""}`);
        experiment.append(element("strong", `${recommendation.id}${recommendation.isSuppressed ? " · suppressed" : " · suggested experiment"}`));
        experiment.append(element("p", recommendation.action));
        experiment.append(element("p", `Why: ${recommendation.reason}`));
        experiment.append(element("p", `Verify: ${recommendation.verificationMetric} (${recommendation.expectedDirection}). ${recommendation.tradeOffsAndCaveats}`, "finding-meta"));
        if (recommendation.suppressionReason) experiment.append(element("p", recommendation.suppressionReason, "finding-meta"));
        body.append(experiment);
      }
      card.append(body);
      container.append(card);
    }

    const referencedRecommendations = new Set(report.findings.flatMap(finding => finding.recommendationIds));
    const coordinated = report.recommendations.filter(recommendation => !referencedRecommendations.has(recommendation.id));
    if (coordinated.length) {
      container.append(element("h3", "Coordinated recommendations"));
      for (const recommendation of coordinated) {
        const experiment = element("article", null, `experiment${recommendation.isSuppressed ? " suppressed" : ""}`);
        experiment.append(element("strong", `${recommendation.id}${recommendation.isSuppressed ? " · suppressed" : " · suggested experiment"}`));
        experiment.append(element("p", recommendation.observation));
        experiment.append(element("p", recommendation.action));
        experiment.append(element("p", `Verify: ${recommendation.verificationMetric} (${recommendation.expectedDirection}). ${recommendation.tradeOffsAndCaveats}`, "finding-meta"));
        if (recommendation.suppressionReason) experiment.append(element("p", recommendation.suppressionReason, "finding-meta"));
        container.append(experiment);
      }
    }
    document.getElementById("severity-filter").addEventListener("change", event => {
      const selected = event.target.value;
      for (const card of container.querySelectorAll(".finding")) {
        card.hidden = selected !== "all" && card.dataset.severity !== selected;
      }
    });
  }

  function setLayerRange(minimum, maximum) {
    state.minLayer = minimum;
    state.maxLayer = maximum;
    document.getElementById("layer-min").value = minimum ?? "";
    document.getElementById("layer-max").value = maximum ?? "";
    renderCharts();
  }

  function inLayerRange(layer) {
    return (state.minLayer === null || layer >= state.minLayer) &&
      (state.maxLayer === null || layer <= state.maxLayer);
  }

  function configureFilters() {
    const minimum = document.getElementById("layer-min");
    const maximum = document.getElementById("layer-max");
    minimum.value = state.minLayer ?? "";
    maximum.value = state.maxLayer ?? "";
    const update = () => {
      state.minLayer = minimum.value === "" ? null : Number(minimum.value);
      state.maxLayer = maximum.value === "" ? null : Number(maximum.value);
      renderCharts();
    };
    minimum.addEventListener("change", update);
    maximum.addEventListener("change", update);
    document.getElementById("reset-filters").addEventListener("click", () => {
      setLayerRange(layerValues.length ? Math.min(...layerValues) : null, layerValues.length ? Math.max(...layerValues) : null);
    });
    document.getElementById("frequency-window").addEventListener("change", event => {
      state.frequencyWindow = Number(event.target.value);
      renderFrequency();
    });
    document.getElementById("spatial-filter").addEventListener("change", event => {
      state.spatialFilter = event.target.value;
      renderSpatial();
    });
  }

  function palette() {
    const style = getComputedStyle(document.documentElement);
    return {
      text: style.getPropertyValue("--text").trim(),
      muted: style.getPropertyValue("--muted").trim(),
      line: style.getPropertyValue("--line").trim(),
      accent: style.getPropertyValue("--accent").trim(),
      accent2: style.getPropertyValue("--accent-2").trim(),
      warning: style.getPropertyValue("--warning").trim()
    };
  }

  function begin(canvas) {
    const ratio = window.devicePixelRatio || 1;
    const width = Math.max(280, canvas.clientWidth);
    const height = canvas.clientHeight || 310;
    canvas.width = Math.floor(width * ratio);
    canvas.height = Math.floor(height * ratio);
    const context = canvas.getContext("2d");
    context.setTransform(ratio, 0, 0, ratio, 0, 0);
    context.clearRect(0, 0, width, height);
    context.font = "12px system-ui, sans-serif";
    return { context, width, height, colors: palette(), left: 48, right: 14, top: 16, bottom: 34 };
  }

  function scales(frame, points, xValue, yValue) {
    const xs = points.map(xValue);
    const ys = points.map(yValue);
    let minX = Math.min(...xs), maxX = Math.max(...xs), minY = Math.min(0, ...ys), maxY = Math.max(...ys);
    if (minX === maxX) { minX -= 0.5; maxX += 0.5; }
    if (minY === maxY) maxY = minY + 1;
    const plotWidth = frame.width - frame.left - frame.right;
    const plotHeight = frame.height - frame.top - frame.bottom;
    return {
      x: value => frame.left + ((value - minX) / (maxX - minX)) * plotWidth,
      y: value => frame.top + plotHeight - ((value - minY) / (maxY - minY)) * plotHeight,
      minX, maxX, minY, maxY, plotWidth, plotHeight
    };
  }

  function axes(frame, scale, xLabel, yLabel) {
    const { context: ctx, colors } = frame;
    ctx.strokeStyle = colors.line;
    ctx.fillStyle = colors.muted;
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(frame.left, frame.top);
    ctx.lineTo(frame.left, frame.top + scale.plotHeight);
    ctx.lineTo(frame.left + scale.plotWidth, frame.top + scale.plotHeight);
    ctx.stroke();
    ctx.fillText(number.format(scale.maxY), 4, frame.top + 5);
    ctx.fillText(number.format(scale.minY), 4, frame.top + scale.plotHeight);
    ctx.fillText(xLabel, frame.left + scale.plotWidth - ctx.measureText(xLabel).width, frame.height - 6);
    ctx.save();
    ctx.translate(12, frame.top + scale.plotHeight / 2);
    ctx.rotate(-Math.PI / 2);
    ctx.fillText(yLabel, 0, 0);
    ctx.restore();
  }

  function emptyChart(canvas, message) {
    const frame = begin(canvas);
    frame.context.fillStyle = frame.colors.muted;
    frame.context.textAlign = "center";
    frame.context.fillText(message, frame.width / 2, frame.height / 2);
    frame.context.textAlign = "start";
    hitMaps.set(canvas, []);
  }

  function lineChart(canvas, points, xValue, yValue, label, xLabel, yLabel) {
    if (!points.length) return emptyChart(canvas, "No data in the selected range");
    const frame = begin(canvas);
    const scale = scales(frame, points, xValue, yValue);
    axes(frame, scale, xLabel, yLabel);
    const hits = [];
    frame.context.strokeStyle = frame.colors.accent;
    frame.context.lineWidth = 2;
    frame.context.beginPath();
    points.forEach((point, index) => {
      const x = scale.x(xValue(point)), y = scale.y(yValue(point));
      if (index === 0) frame.context.moveTo(x, y); else frame.context.lineTo(x, y);
      hits.push({ x, y, text: label(point) });
    });
    frame.context.stroke();
    for (const hit of hits) {
      frame.context.fillStyle = frame.colors.accent2;
      frame.context.beginPath();
      frame.context.arc(hit.x, hit.y, 3, 0, Math.PI * 2);
      frame.context.fill();
    }
    hitMaps.set(canvas, hits);
  }

  function scatterChart(canvas, points, xValue, yValue, label, xLabel, yLabel, colorValue) {
    if (!points.length) return emptyChart(canvas, "No data in the selected range");
    const frame = begin(canvas);
    const scale = scales(frame, points, xValue, yValue);
    axes(frame, scale, xLabel, yLabel);
    const hits = [];
    for (const point of points) {
      const x = scale.x(xValue(point)), y = scale.y(yValue(point));
      frame.context.fillStyle = colorValue ? colorValue(point, frame.colors) : frame.colors.accent;
      frame.context.globalAlpha = 0.72;
      frame.context.beginPath();
      frame.context.arc(x, y, 3, 0, Math.PI * 2);
      frame.context.fill();
      hits.push({ x, y, text: label(point) });
    }
    frame.context.globalAlpha = 1;
    hitMaps.set(canvas, hits);
  }

  function barChart(canvas, bars, label, xLabel, yLabel) {
    if (!bars.length) return emptyChart(canvas, "No histogram data");
    const frame = begin(canvas);
    const points = bars.map((bar, index) => ({ ...bar, index }));
    const scale = scales(frame, points, point => point.index, point => point.count);
    axes(frame, scale, xLabel, yLabel);
    const width = Math.max(2, scale.plotWidth / bars.length - 4);
    const hits = [];
    for (const point of points) {
      const x = scale.x(point.index), y = scale.y(point.count), bottom = scale.y(0);
      frame.context.fillStyle = frame.colors.accent;
      frame.context.fillRect(x - width / 2, y, width, Math.max(1, bottom - y));
      hits.push({ x, y, text: label(point) });
    }
    hitMaps.set(canvas, hits);
  }

  function renderLayers() {
    const points = report.retractionsPerLayer.points.filter(point => inLayerRange(point.layer));
    lineChart(
      document.getElementById("layer-chart"), points,
      point => point.layer, point => point.retractions,
      point => `Layer ${point.layer}, Z ${number.format(point.z)} mm: ${integer.format(point.retractions)} retracts, ${percent.format(point.shortTravelRatio)} short`,
      "layer", "retractions");
    document.getElementById("layer-caption").textContent = points.length
      ? `${integer.format(points.length)} layers shown. Values are exact.`
      : "No layers in the selected range.";
  }

  function frequencySeries() {
    const windowSeconds = state.frequencyWindow;
    const bins = new Map();
    for (const event of report.frequencyTimeline.events.filter(point => inLayerRange(point.layer))) {
      const bucket = Math.floor(event.seconds / windowSeconds) * windowSeconds;
      bins.set(bucket, (bins.get(bucket) || 0) + 1);
    }
    return [...bins.entries()].sort((a, b) => a[0] - b[0]).map(([seconds, count]) => ({ seconds, frequency: count / windowSeconds }));
  }

  function renderFrequency() {
    const points = frequencySeries();
    lineChart(
      document.getElementById("frequency-chart"), points,
      point => point.seconds, point => point.frequency,
      point => `${number.format(point.seconds)} s: ${number.format(point.frequency)} retracts/s`,
      "estimated seconds", "retractions/s");
    const exactPeak = state.frequencyWindow === 1 ? report.frequencyTimeline.peakOneSecond : state.frequencyWindow === 5 ? report.frequencyTimeline.peakFiveSeconds : report.frequencyTimeline.peakThirtySeconds;
    const caveat = report.frequencyTimeline.isSampled ? " The plotted series uses a bounded sample." : " The plotted series includes every timed retraction.";
    document.getElementById("frequency-caption").textContent = `Exact peak for ${state.frequencyWindow} s window: ${number.format(exactPeak)}/s.${caveat}`;
  }

  function renderHistograms() {
    barChart(document.getElementById("travel-histogram"), report.protectedTravelHistogram.bars,
      point => `${point.label} ${report.protectedTravelHistogram.unit}: ${integer.format(point.count)}`,
      "travel bucket", "retractions");
    barChart(document.getElementById("retraction-histogram"), report.retractionDistanceHistogram.bars,
      point => `${point.label} ${report.retractionDistanceHistogram.unit}: ${integer.format(point.count)}`,
      "distance bucket", "retractions");
  }

  function renderScatter() {
    const points = report.retractionScatter.points.filter(point => inLayerRange(point.layer));
    scatterChart(document.getElementById("scatter-chart"), points,
      point => point.layer, point => point.protectedTravel,
      point => `Layer ${point.layer}: ${number.format(point.protectedTravel)} mm travel, ${number.format(point.retractDistance)} mm retract`,
      "layer", "protected travel (mm)");
    document.getElementById("scatter-caption").textContent = report.retractionScatter.isSampled
      ? `${integer.format(points.length)} bounded deterministic sample points shown.`
      : `${integer.format(points.length)} points shown.`;
  }

  function spatialMatches(point) {
    if (!inLayerRange(point.layer)) return false;
    if (state.spatialFilter === "short") return point.isShortTravel;
    if (state.spatialFilter === "bursts") return point.isBurst;
    if (state.spatialFilter === "outliers") return point.isDistanceOutlier;
    return true;
  }

  function renderSpatial() {
    const points = report.spatialRetractions.points.filter(spatialMatches);
    scatterChart(document.getElementById("spatial-chart"), points,
      point => point.x, point => point.y,
      point => `XY ${number.format(point.x)}, ${number.format(point.y)} · layer ${point.layer} · protected ${number.format(point.protectedTravel)} mm`,
      "X (mm)", "Y (mm)",
      (point, colors) => point.isDistanceOutlier ? colors.warning : point.isShortTravel ? colors.accent2 : colors.accent);
    document.getElementById("spatial-caption").textContent = `${integer.format(points.length)} ${report.spatialRetractions.isSampled ? "sampled " : ""}locations shown for “${state.spatialFilter}”.`;
  }

  function renderCharts() {
    renderLayers();
    renderFrequency();
    renderHistograms();
    renderScatter();
    renderSpatial();
  }

  function renderThresholds() {
    const body = document.getElementById("threshold-table");
    for (const point of report.thresholdSimulation.points) {
      const row = document.createElement("tr");
      row.append(element("td", `${number.format(point.candidateThreshold)} mm`));
      row.append(element("td", integer.format(point.existingRetractionsBelowThreshold)));
      row.append(element("td", percent.format(point.share)));
      body.append(row);
    }
    if (!report.thresholdSimulation.points.length) {
      const row = document.createElement("tr");
      const cell = element("td", "No threshold candidates were configured.");
      cell.colSpan = 3;
      row.append(cell);
      body.append(row);
    }
    document.getElementById("threshold-caveat").textContent = report.thresholdSimulation.caveat;
  }

  function renderMethodology() {
    const list = document.getElementById("methodology-list");
    for (const item of report.methodologyAndLimitations) list.append(element("li", item));
  }

  function nearestHit(canvas, clientX, clientY) {
    const hits = hitMaps.get(canvas) || [];
    const rect = canvas.getBoundingClientRect();
    const x = clientX - rect.left, y = clientY - rect.top;
    let nearest = null, distance = Infinity;
    for (const hit of hits) {
      const candidate = Math.hypot(hit.x - x, hit.y - y);
      if (candidate < distance) { nearest = hit; distance = candidate; }
    }
    return distance <= 20 ? nearest : null;
  }

  function showTooltip(hit, clientX, clientY) {
    if (!hit) { tooltip.style.display = "none"; return; }
    tooltip.textContent = hit.text;
    tooltip.style.display = "block";
    tooltip.style.left = `${Math.min(window.innerWidth - 295, clientX + 12)}px`;
    tooltip.style.top = `${Math.min(window.innerHeight - 80, clientY + 12)}px`;
  }

  function configureChartInteraction() {
    for (const canvas of document.querySelectorAll("canvas")) {
      canvas.addEventListener("pointermove", event => showTooltip(nearestHit(canvas, event.clientX, event.clientY), event.clientX, event.clientY));
      canvas.addEventListener("pointerleave", () => showTooltip(null));
      canvas.addEventListener("focus", () => {
        keyboardIndexes.set(canvas, 0);
        const hit = (hitMaps.get(canvas) || [])[0];
        if (hit) tooltip.textContent = hit.text;
      });
      canvas.addEventListener("keydown", event => {
        if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
        const hits = hitMaps.get(canvas) || [];
        if (!hits.length) return;
        event.preventDefault();
        const direction = event.key === "ArrowRight" ? 1 : -1;
        const index = Math.max(0, Math.min(hits.length - 1, (keyboardIndexes.get(canvas) || 0) + direction));
        keyboardIndexes.set(canvas, index);
        canvas.setAttribute("aria-label", `${canvas.getAttribute("aria-label").split(":")[0]}: ${hits[index].text}`);
        tooltip.textContent = hits[index].text;
      });
    }
  }

  let resizeTimer;
  window.addEventListener("resize", () => {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(renderCharts, 120);
  });
  const themeQuery = window.matchMedia("(prefers-color-scheme: dark)");
  themeQuery.addEventListener?.("change", renderCharts);

  renderKpis();
  renderFindings();
  configureFilters();
  renderThresholds();
  renderMethodology();
  configureChartInteraction();
  renderCharts();
})();
