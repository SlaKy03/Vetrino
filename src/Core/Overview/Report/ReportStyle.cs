namespace Vetrino.Core.Overview.Report;

/// <summary>
/// The style of the HTML report, written in the file itself. The colours follow the window: the same light and dark
/// palettes, picked by the system setting, with a switch in the page (a plain tick box, no script) to change them.
/// The printed page is always light.
/// </summary>
internal static class ReportStyle
{
    // Text on the page background is at least 4.5:1 (checked by the tests), so it stays readable when printed in grey.
    internal const string LightColours = """
          --bg: #EFF1F5; --card: #FFFFFF; --head: #E6E9EF; --line: #CCD0DA; --line-soft: #E6E9EF;
          --text: #4C4F69; --muted: #5C5F77; --accent: #8839EF; --track: #CCD0DA;
          --good: #2F7D1F; --warn: #A84600; --warn-bg: #FDF0E0;
        """;

    internal const string DarkColours = """
          --bg: #181825; --card: #1E1E2E; --head: #313244; --line: #45475A; --line-soft: #313244;
          --text: #CDD6F4; --muted: #A6ADC8; --accent: #CBA6F7; --track: #313244;
          --good: #A6E3A1; --warn: #FAB387; --warn-bg: #3A3030;
        """;

    internal static readonly string Css = $$"""
        :root { {{LightColours}} color-scheme: light; }
        @media (prefers-color-scheme: dark) { :root { {{DarkColours}} color-scheme: dark; } }
        @media (prefers-color-scheme: light) { :root:has(#theme:checked) { {{DarkColours}} color-scheme: dark; } }
        @media (prefers-color-scheme: dark) { :root:has(#theme:checked) { {{LightColours}} color-scheme: light; } }

        *, *::before, *::after { box-sizing: border-box; }
        html { -webkit-text-size-adjust: 100%; }
        body { margin: 0; background: var(--bg); color: var(--text); font: 0.9375rem/1.5 "Segoe UI", system-ui, -apple-system, "Helvetica Neue", Arial, sans-serif; }
        .page { max-width: 72rem; margin: 0 auto; padding: 1.75rem 2rem 2.5rem; }
        .sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
        h1, h2, h3, p, ul { margin: 0; }
        ul { padding: 0; list-style: none; }

        .masthead { display: flex; flex-wrap: wrap; align-items: flex-end; justify-content: space-between; gap: 0.75rem 2rem; padding-bottom: 0.9rem; border-bottom: 2px solid var(--line); }
        .masthead h1 { font-size: 1.65rem; line-height: 1.2; font-weight: 700; overflow-wrap: anywhere; }
        .eyebrow { font-size: 0.75rem; font-weight: 600; letter-spacing: 0.06em; text-transform: uppercase; color: var(--accent); }
        .sub, .stamp { color: var(--muted); }
        .stamp { font-size: 0.8125rem; text-align: right; }
        .theme-switch { display: inline-block; margin-top: 0.4rem; padding: 0.15rem 0.7rem; border: 1px solid var(--line); border-radius: 999px; background: var(--card); color: var(--muted); font-size: 0.8125rem; cursor: pointer; user-select: none; }
        .sr:focus-visible + .theme-switch { outline: 2px solid var(--accent); outline-offset: 2px; }

        .banner { margin-top: 1.25rem; padding: 0.8rem 1rem; background: var(--card); border: 1px solid var(--line); border-left: 0.3rem solid var(--good); border-radius: 0.6rem; }
        .banner.warn { background: var(--warn-bg); border-left-color: var(--warn); }
        .banner h2 { font-size: 1rem; font-weight: 700; color: var(--text); }
        .banner.good h2 .mark { color: var(--good); }
        .banner.warn h2 .mark { color: var(--warn); }
        .banner ul { margin-top: 0.4rem; padding-left: 1.2rem; list-style: disc; }
        .banner li + li { margin-top: 0.15rem; }
        .banner li::marker { color: var(--warn); }

        .cards { display: grid; grid-template-columns: repeat(var(--cols, 4), minmax(0, 1fr)); gap: 0.75rem; margin-top: 1.25rem; }
        .card { min-width: 0; padding: 0.75rem 0.9rem; background: var(--card); border: 1px solid var(--line); border-radius: 0.7rem; }
        .card.warn { border-color: var(--warn); }
        .card-label { font-size: 0.75rem; font-weight: 600; letter-spacing: 0.04em; text-transform: uppercase; color: var(--muted); }
        .card-value { margin-top: 0.3rem; font-size: 1.0625rem; font-weight: 600; line-height: 1.3; overflow-wrap: anywhere; }
        .card-sub { margin-top: 0.15rem; font-size: 0.8125rem; color: var(--muted); overflow-wrap: anywhere; }
        .card.good .card-value { color: var(--good); }
        .card.warn .card-value { color: var(--warn); }
        .meter { display: block; height: 0.375rem; margin-top: 0.6rem; overflow: hidden; border-radius: 999px; background: var(--track); }
        .meter > span { display: block; height: 100%; border-radius: 999px; background: var(--accent); }
        .warn .meter > span { background: var(--warn); }

        .panels { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 1.75rem 1.5rem; margin-top: 1.75rem; }
        .panel { display: flex; flex-direction: column; min-width: 0; }
        .panel.wide { grid-column: 1 / -1; }
        .panel > .box { flex: 1 1 auto; }
        .panel-head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.25rem 0.75rem; margin-bottom: 0.5rem; }
        .panel h2 { font-size: 1.0625rem; font-weight: 700; color: var(--accent); }
        .panel h3 { margin: 1rem 0 0.4rem; font-size: 0.8125rem; font-weight: 600; letter-spacing: 0.04em; text-transform: uppercase; color: var(--muted); }
        .panel h3:first-of-type { margin-top: 0; }
        .chip { display: inline-block; padding: 0 0.55rem; border: 1px solid var(--warn); border-radius: 999px; background: var(--warn-bg); color: var(--warn); font-size: 0.75rem; font-weight: 600; }

        .box { overflow-x: auto; background: var(--card); border: 1px solid var(--line); border-radius: 0.6rem; }
        .box:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
        table { width: 100%; border-collapse: collapse; font-size: 0.8125rem; }
        th, td { padding: 0.4rem 0.75rem; text-align: left; vertical-align: top; overflow-wrap: anywhere; border-top: 1px solid var(--line-soft); }
        tr:first-child > th, tr:first-child > td { border-top: 0; }
        thead th { background: var(--head); font-weight: 600; border-top: 0; border-bottom: 1px solid var(--line); white-space: nowrap; }
        .kv th { width: 30%; min-width: 9rem; font-weight: 600; }
        .kv tr.detail th { padding-left: 1.75rem; font-weight: 400; color: var(--muted); }
        .kv tr.detail td { color: var(--muted); }
        tr.warn > * { background: var(--warn-bg); }
        td.num, th.num { text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; }
        td.code { font-family: ui-monospace, "Cascadia Mono", Consolas, "Liberation Mono", monospace; font-size: 0.78rem; }
        .good { color: var(--good); }
        td.warn, .kv tr.warn td, .kv tr.warn th { color: var(--warn); }
        .mark { display: inline-block; width: 1.2em; font-weight: 700; }
        td.num .mark { width: auto; margin-right: 0.35em; }
        .usage { display: flex; align-items: center; justify-content: flex-end; gap: 0.5rem; }
        .usage .meter { flex: 1 1 4rem; min-width: 4rem; max-width: 8rem; margin-top: 0; }

        .groups { display: grid; grid-template-columns: repeat(var(--cols, 2), minmax(0, 1fr)); gap: 0.75rem; }
        .group { min-width: 0; padding: 0.75rem 0.9rem; background: var(--card); border: 1px solid var(--line); border-radius: 0.6rem; }
        .group.main { border-color: var(--accent); }
        .group-head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.25rem 0.5rem; }
        .badge { padding: 0 0.5rem; border: 1px solid var(--accent); border-radius: 999px; color: var(--accent); font-size: 0.75rem; font-weight: 600; }
        .group-value { margin-top: 0.2rem; font-size: 1.0625rem; font-weight: 600; overflow-wrap: anywhere; }
        .group-sub { color: var(--muted); font-size: 0.8125rem; overflow-wrap: anywhere; }
        .group dl { display: grid; grid-template-columns: max-content minmax(0, 1fr); gap: 0.2rem 0.75rem; margin: 0.6rem 0 0; font-size: 0.8125rem; }
        .group dt { color: var(--muted); }
        .group dd { margin: 0; overflow-wrap: anywhere; }
        .panel h3 + .groups { margin-top: 0; }
        .panel .groups + h3 { margin-top: 1.5rem; }

        footer { margin-top: 2rem; padding-top: 0.9rem; border-top: 1px solid var(--line); color: var(--muted); font-size: 0.8125rem; }

        @media (max-width: 60rem) {
          .cards, .groups { grid-template-columns: repeat(2, minmax(0, 1fr)); }
          .panels { grid-template-columns: minmax(0, 1fr); }
        }
        @media (max-width: 36rem) {
          .page { padding: 1rem; }
          .cards, .groups { grid-template-columns: minmax(0, 1fr); }
          .stamp { text-align: left; }
          .kv th { width: 38%; min-width: 0; }
        }

        @page { margin: 14mm; }
        @media print {
          :root, :root:has(#theme:checked) { {{LightColours}} color-scheme: light; }
          * { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
          body { background: #fff; font-size: 10.5pt; }
          .page { max-width: none; padding: 0; }
          .theme-switch, .sr:focus-visible + .theme-switch { display: none; }
          .box { overflow: visible; }
          .panel h2, .panel h3 { break-after: avoid; }
          .card, .group, .banner, tr { break-inside: avoid; }
        }
        """;
}
