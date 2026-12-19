# PharmaTrace design

The style is dark, technical, modern and simple. Build the Angular screens to match the pictures in `docs/design/`.

## Files

| Screen | Picture | HTML reference | Built in |
| --- | --- | --- | --- |
| Packing | `design/packing.png`, `design/packing-phone.png` | `design/packing.html` | Milestone 4 |
| Packing, refused scan | `design/packing-refused.png` | `design/packing-refused.html` | Milestone 4 |
| Receiving | `design/receiving.png`, `design/receiving-phone.png` | `design/receiving.html` | Milestone 5 |
| Box history | `design/box-history.png` | `design/box-history.html` | Milestone 7 |

The HTML files are static examples. Open them in a browser and read exact sizes from them. Do not copy their inline styles into Angular; use the tokens below and component styles.

**Login** has no picture. Amr chose its layout: the product name and the journey on the left, the form on the right, and on a phone the form first. The code is in `client/src/app/features/identity/login-page`.

The logo and the name are one shared component, `pt-brand`. Use it everywhere.

**Admin screens and passwords** (companies, one company, change password) have no picture. They use plain lists and one form that opens on the same screen. The code is in `client/src/app/features/identity`.

**Products and batches** follow the same style. The code is in `client/src/app/features/catalog`. A company page shows five products at a time, only for a factory. "Show all in a table" opens every product in a popup with lines like a sheet (`products-table-dialog`).

**Batch page** (`client/src/app/features/serialization`): one main button starts production. Then it lists the boxes, with a search by serial. "Show code" opens the DataMatrix. The code is always black on white with an empty border, also on the dark screen, because scanners need it. While the line runs, the page shows three large numbers (good, bad, waiting) and a progress bar. They change by themselves. Each number has a word above it, and a short text says if the live connection is lost.

**Packing** (`client/src/app/features/packing`) follows the pictures. `/packing` chooses the packing place (the browser remembers it), lists the cartons and pallets there, and opens new ones. The buttons "Open" and "Closed" choose which ones. A closed carton says if it is on a pallet. `/packing/cartons/:id` is the picture. Below 1200 px the carton panel moves under the scans. "Last scans" is kept only while the page is open. After closing, the page offers "Open a new carton". `/packing/pallets/:id` has no picture; it uses the same layout, with a list of the cartons on the pallet in place of the grid.

**Shipments** (`client/src/app/features/logistics`) have no picture for sending. `/shipments` lists them with the buttons "Loading", "On the way" and "Cancelled". `/shipments/new` asks where the goods are and where they go. `/shipments/:id` uses the same work layout as a pallet.

**Receiving** (`/receiving`, `/receiving/:id`) follows the pictures. On a phone each unit has two columns, so the status is not cut off. Above 24 units the tiles become numbers. After "Finish" the scan field stays while something is missing, for a late arrival. "News" under both lists says what happened at the other company. The menu item "Stock" in the picture is not planned yet.

The other screens have no design yet. Before building one, follow these rules, show Amr a simple first version, and ask for approval.

## Design rules

- **One main job per screen.** A work screen has one large scan field and one main button.
- **The scan result is the biggest thing on the screen.** It uses a color, an icon, a word, a short reason and a sound.
- **Keyboard first.** After each scan, the cursor returns to the scan field.
- **Each role has its own short menu.**
- **Design every state:** loading, empty, error and no connection.
- **Screens work on a phone.** Columns move under each other, and nothing is cut off at 390 px width.
- **Simple words on screen.** Buttons say what happens: "Close carton with 32 boxes", not "Submit". Errors say what is wrong and what to do next.
- **Keep it simple.** No gradients, no decoration, no extra cards. Use accepted, refused and attention colors only for results and problems.
- **English now, Arabic later.** Use logical CSS (`margin-inline`, `padding-inline`) so right-to-left can be added.

## Tokens

Put these in `client/src/styles.css` and use them everywhere.

```css
:root {
  color-scheme: dark;
  --pt-bg: #161c22;
  --pt-surface: #1f272f;
  --pt-raised: #2a343e;
  --pt-line: #3d4a56;
  --pt-text: #eef3f6;
  --pt-text-quiet: #a9b8c4;
  --pt-accent: #93d5f5;
  --pt-on-accent: #08222f;
  --pt-ok: #74e2b4;
  --pt-on-ok: #07291c;
  --pt-refused: #ff8c78;
  --pt-on-refused: #3a0d05;
  --pt-attention: #f5c05e;
  --pt-on-attention: #2e1f00;
  --pt-font: "Atkinson Hyperlegible Next", system-ui, sans-serif;
  --pt-font-code: "Atkinson Hyperlegible Mono", monospace;
  --pt-radius-control: 10px;
  --pt-radius-panel: 14px;
}
```

| Token | Use |
| --- | --- |
| `--pt-accent` | Main button, scan field border, full places in a carton, focus ring |
| `--pt-ok` | Accepted, arrived |
| `--pt-refused` | Refused, wrong item |
| `--pt-attention` | Missing, waiting, finish with a problem |

Text on a colored background uses the matching `--pt-on-*` color.

## Text

| Use | Size and weight |
| --- | --- |
| Screen title | 36 px, 700 |
| Scan result word | 64 px on Packing, 40 px on Receiving, 36 px on a phone, 700 |
| Main number, such as 32 of 50 | 88 px, 700 |
| Section title | 18 px, 600 |
| Body | 18 px, 400 |
| Smallest text | 16 px (13 px only inside the small phone tiles) |

- Install the fonts with `pnpm --filter client add @fontsource/atkinson-hyperlegible-next @fontsource/atkinson-hyperlegible-mono`, so the app does not need Google Fonts.
- Use the code font only for serials, GTIN, GLN, SSCC and temporary passwords. The font keeps 0 and O different.
- Show an SSCC in groups of six: `395060 000000 000412`.

## Sizes

- Scan field: 76 px high. Main button: 64 px high. Any other button or link: at least 44 px high.
- Page side space: 40 px on a computer, 16 px on a phone. Maximum content width: 1440 px.

## Angular Material

Use Angular Material for dialogs, menus, date pickers and form fields, themed with these tokens. Build these parts ourselves as shared components: scan field, scan result, carton grid, sent and arrived comparison, journey line.

## Shared parts

Use these before writing new ones. The classes are in `client/src/styles.css`, the components in `client/src/app/shared`.

| Part | Use |
| --- | --- |
| `.pt-title`, `.pt-section-title`, `.pt-quiet`, `.pt-code`, `.pt-badge` | Text |
| `.pt-button-main`, `.pt-button` | The one main button, and every other button or link that looks like one |
| `.pt-form`, `.pt-actions`, `.pt-list` | A form panel, a row of buttons, a simple list |
| `pt-problem` | What is wrong and what to do next |
| `pt-pager` | Moves between the pages of a list |
| `confirm()` | Asks before a change that stops somebody's work |
| `ptFocusFirst` | Puts the cursor in the first field of a form that opens |
| `Action` | Sends one change, blocks a double click, keeps the problem text |
| `pt-scan-field` | The 76 px field for a USB scanner. Enter sends; the field empties at once |
| `pt-scan-result` | The big result panel with color, icon, word, reason and a short sound (Web Audio, no files) |
| `ScanSession`, `pt-last-scans` | Sends scans one after another, and keeps the result and the list "Last scans" |
| `pt-arrival-grid` | Sent and arrived: one tile for each pallet and carton, the missing ones dashed |
| `pt-carton-grid` | One square for each place in a carton, the newest box white. Above 100 places, a bar |

## Accessibility

- Text contrast is at least 4.5:1.
- Never use color alone: add an icon and a word.
- Announce the scan result with `aria-live="assertive"`.
- Show a clear focus ring, and respect reduced motion.
