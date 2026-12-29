# Nashi themes

A theme is one JSON file with colors and shapes. It contains no code, so a theme from someone else is safe to add.

## Use a theme

**Settings → Appearance → Add a theme…**, or put the file in `~/.config/nashi/themes/`. From a terminal: `nashi theme add file.json`.

To remove a theme, delete its file from that folder.

## Make one

1. Choose **Settings → Appearance → Make your own**. Nashi creates `my-theme.json`, selects it and opens it in your text editor.
2. Change a color and save. Nashi changes at once.
3. Run `nashi theme check my-theme.json`. It reports mistakes and text that is hard to read.

The smallest theme has three colors:

```json
{
  "name": "Night",
  "dark": { "background": "#1a1b26", "text": "#c0caf5", "accent": "#7aa2f7" }
}
```

Give `dark`, `light` or both. With only one, Nashi always uses that look.

### Colors

Write them as `#rrggbb`. Nashi works out the ones you leave out.

| Name | Where you see it |
| --- | --- |
| `background` | Behind everything (required) |
| `text` | Text (required) |
| `accent` | Main button and the chosen petal (required) |
| `accent2` | Second color of that gradient |
| `accentText` | Text on the accent |
| `surface` | Cards and petals |
| `inset` | Buttons, tiles and the ring behind the wheel |
| `muted` | Less important text |
| `line` | Outlines |
| `hover` | A button under the pointer |
| `highlight` | The open tab |
| `link` | Sliders, checkboxes and accent-colored text |
| `wheelLine` | Outlines of the wheel |

### Shape

| Name | Value |
| --- | --- |
| `corners` | Roundness of cards, 0 to 40. Buttons follow it. |
| `border` | Width of outlines, 0 to 5 |
| `shadow` | `none`, `soft` or `hard` |
| `opacity` | 0.3 to 1. Below 1 your desktop shows through; Hyprland blurs it if blur is on. |

## Share it

Themes in this folder come with Nashi, so everyone can choose them. To add yours, open a pull request with one file, `linux/themes/your-theme.json`:

- `nashi theme check` says OK.
- `author` has your name, or the name of the palette's author.
- The file name uses small letters, digits and `-`.
- Add a screenshot of the wheel to the pull request.
