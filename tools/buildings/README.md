# The buildings of the board

`paint.py` paints the cities, the airport and the factories, lit like the land in `wwwroot/js/land-painter.js`. After changing it, make the pictures again (about a minute):

```
pip install -r tools/buildings/requirements.txt
python tools/buildings/paint.py
```

Without arguments it writes all 17 pictures to `src/Wolfgang.Conflict.Classic.UI.Blazor/wwwroot/images/buildings`. To try something, give another folder and the names of some pictures: `paint.py out city-1 airport`.
