# The pixel font

`glyphs.txt` holds the letters of the game's own pixel font, drawn for this game. After changing it, build the font the page uses:

```
pip install fonttools
python tools/pixel-font/make_font.py src/Wolfgang.Conflict.Classic.UI.Blazor/wwwroot/fonts/conflict-pixel.woff
```

The same letters always give the same file.
