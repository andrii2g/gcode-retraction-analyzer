# Retraction detection and pairing

## Goal

Convert effective extrusion movements into meaningful retract/recovery episodes.

The detector reasons from actual effective E movement, not from textual patterns such as `E-`.

## Definitions

Let effective extrusion movement be `ΔE`.

With epsilon `ε`:

```text
ΔE < -ε      negative extrusion / retract contribution
ΔE > +ε      positive extrusion
|ΔE| <= ε    zero for retraction semantics
```

## Why one-to-one pairing is insufficient

Real G-code can split recovery:

```text
-0.80
+0.30
+0.50
```

or add restart/extra-prime:

```text
-0.80
+0.85
```

Therefore the tracker maintains an outstanding **retraction debt**.

## Retraction debt

On negative E:

```text
debt += abs(ΔE)
retractDistance += abs(ΔE)
```

If there was no outstanding debt before this command, begin a new episode.

On positive E while debt exists:

```text
recoveryDistance += ΔE
debt -= ΔE
```

When debt crosses zero within epsilon, the episode completes.

If positive E exceeds debt, preserve the full recovery amount in the episode and expose the positive remainder to higher-level extrusion accounting as appropriate.

## Recovery delta

For a completed episode:

```text
recoveryDelta = recoveryDistance - retractDistance
```

Interpretation:

- near zero: balanced;
- positive: extra recovery/prime-like behavior;
- negative: incomplete recovery if the episode is nevertheless terminated by a configured rule; normally debt remains outstanding.

## Protected travel

While debt > epsilon, accumulate every physical travel segment.

For XY path segments `d1..dn`:

`protectedTravelXY = Σ di`

Do not compute only the distance between retract and recovery positions.

Also track:

- XYZ path;
- travel segment count;
- elapsed estimated time;
- Z movement;
- layer span if an episode crosses a layer boundary;
- bounding XY box if useful for diagnostics.

## Episode model

A completed episode should eventually expose:

- sequence ID;
- source line start/end;
- layer at retract;
- Z at retract;
- retract XY position;
- recovery XY position;
- retract distance;
- recovery distance;
- recovery delta;
- protected XY travel;
- protected XYZ travel;
- travel segment count;
- duration retracted;
- estimated retract timestamp;
- affected XY bounds;
- completeness/anomaly flags.

## State diagram

```mermaid
stateDiagram-v2
    [*] --> Normal

    Normal --> Retracted: negative E
    Retracted --> Retracted: additional negative E
    Retracted --> Retracted: travel
    Retracted --> Recovering: positive E, debt remains
    Recovering --> Recovering: partial positive E
    Recovering --> Retracted: negative E again
    Recovering --> Normal: debt recovered
    Retracted --> Normal: one-step full recovery
```

## G92 during an episode

A coordinate reset is not physical extrusion and therefore does not itself alter retraction debt. Effective deltas produced after the reset must continue to work correctly.

## EOF

If EOF occurs with debt > epsilon:

- emit an incomplete/unpaired retraction diagnostic;
- preserve useful evidence;
- do not invent a recovery;
- do not crash.

## Firmware-native retraction

`G10/G11` is explicitly outside the initial MVP because its physical distance may depend on firmware settings that are not present in the G-code. Add it only as a future, clearly-modeled feature.
