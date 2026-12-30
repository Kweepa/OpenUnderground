using UnityEngine;
using Screen = UnityEngine.Device.Screen;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

[System.Serializable]
public class MapNote
{
    public string note = "";
    public float x;
    public float y;
}

[System.Serializable]
public class MapPageSaveData
{
    public string mappedRLE = ""; // RLE encoded: "0:100,5,50" = 100 false, 5 true, 50 false
    public List<MapNote> notes = new List<MapNote>();
}

[System.Serializable]
public class MapSaveData
{
    public List<MapPageSaveData> pages = new List<MapPageSaveData>();
    // the notebook on page 0 (MapNotebook): the lines to do, and those done, newest first; null in older saves
    public List<string> notebookTodo = new List<string>();
    public List<string> notebookDone = new List<string>();
    
    // Optimized boolean RLE: start value + comma-separated run lengths
    // Example: "0:100,5,50" = 100 false, 5 true, 50 false
    public static string EncodeMappedToRLE(bool[] mapped)
    {
        if (mapped == null || mapped.Length == 0) return "";
        
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        bool currentValue = mapped[0];
        int count = 1;
        
        // Store starting value
        sb.Append(currentValue ? '1' : '0').Append(':');
        
        for (int i = 1; i < mapped.Length; i++)
        {
            if (mapped[i] == currentValue)
            {
                count++;
            }
            else
            {
                sb.Append(count).Append(',');
                currentValue = !currentValue; // Toggle
                count = 1;
            }
        }
        // Append final run length (no trailing comma)
        sb.Append(count);
        
        return sb.ToString();
    }
    
    public static bool[] DecodeMappedFromRLE(string rle, int expectedLength)
    {
        bool[] result = new bool[expectedLength];
        if (string.IsNullOrEmpty(rle)) return result;
        
        // Parse starting value
        bool currentValue = rle[0] == '1';
        int index = 0;
        
        // Skip "0:" or "1:" prefix
        string[] runs = rle.Substring(2).Split(',');
        
        foreach (string run in runs)
        {
            if (int.TryParse(run, out int count))
            {
                for (int i = 0; i < count && index < expectedLength; i++)
                {
                    result[index++] = currentValue;
                }
                currentValue = !currentValue; // Alternate
            }
        }
        
        return result;
    }
}

public class MapPage
{
    private void CloneStamp(int dx, int dy, int w, int h, int sx, int sy)
    {
        for (int y = 0; y < h; ++y)
        {
            for (int x = 0; x < w; ++x)
            {
                col[320 * (dy + y) + dx + x] = col[320 * (sy + y) + sx + x];
            }
        }
    }

    public void Init()
    {
        bg = GraphicsLoader.ReadBYT("../Data/blnkmap.byt", palIndex: 1);

        col = bg.GetPixels();
        // the parchment's tone, lighter than the original's (mod 1930)
        for (int i = 0; i < col.Length; ++i)
        {
            col[i] = Parchment.Shift(col[i]);
        }

        tintVersion = Parchment.Version;
        
        int[] coords = { 253, 183, 30, 8 };
    
        // overwrite the level indicator with some random noise from elsewhere on the screen
        CloneStamp(coords[0], coords[1], coords[2], coords[3], coords[0] - 32, coords[1]);

        int[] ec = { 271, 56, 32, 26 };
        
        // overwrite the eraser with some noise from elsewhere
        CloneStamp(ec[0], ec[1], ec[2], ec[3], ec[0] - 32, ec[1]);

        blank = (Color[])col.Clone();
        painted = new bool[col.Length];
        bg.SetPixels(col);
        bg.Apply();
    }

    /// <summary>
    /// Wipes the page back to the blank parchment, to be drawn again from its mapped tiles when its
    /// level is next played.
    /// </summary>
    public void Clear()
    {
        if (blank == null)
        {
            return;
        }
        col = (Color[])blank.Clone();
        painted = new bool[col.Length];
        bg.SetPixels(col);
        bg.Apply();
        needsRedraw = true;
    }

    /// <summary>
    /// Draws the page again from the blank parchment. A tile draws its walls on its neighbours'
    /// pixels and darkens what is there, so a tile cannot be drawn again on its own without leaving
    /// or erasing someone else's line: when a hidden tile comes out, the whole page is drawn again.
    /// </summary>
    /// <summary>
    /// Makes the page again in the parchment's tone in force, its mapped tiles drawn again, or left to be drawn when
    /// its level is next played.
    /// </summary>
    public void Retint(int levelIndex)
    {
        Init();
        if (levelIndex <= 0 || levelIndex >= LevelLoader.sLevelLoader.levels.Length)
        {
            return;
        }

        if (LevelLoader.sLevelLoader.levels[levelIndex] != null)
        {
            Redraw(levelIndex);
        }
        else
        {
            Clear();
        }
    }

    /// <summary>A floor on this page moved since it was drawn (MapScreen.FloorMoved()).</summary>
    public bool floorsMoved;

    public void Redraw(int levelIndex)
    {
        floorsMoved = false;
        Level level = LevelLoader.sLevelLoader.levels[levelIndex];
        if (blank == null || level == null)
        {
            return;
        }
        col = (Color[])blank.Clone();
        painted = new bool[col.Length];
        for (int i = 0; i < 64 * 64; ++i)
        {
            if (mapped[i])
            {
                UpdateTile(level.tiles[i % 64, i / 64], levelIndex);
            }
        }
        bg.SetPixels(col);
        bg.Apply();
    }

    private void DrawWall(Color[] c, int p, Tile t, int dir, int x, int y, int levelIndex)
    {
        // dir 0, 1, 2, 3 = n, e, s, w
        int nx = Mathf.Clamp(x + (dir == 1 ? 1 : 0) - (dir == 3 ? 1 : 0), 0, 63);
        int ny = Mathf.Clamp(y + (dir == 0 ? 1 : 0) - (dir == 2 ? 1 : 0), 0, 63);
        // Get tile from the specified level, not the currently loaded level
        Tile n = null;
        if (levelIndex >= 1 && levelIndex < LevelLoader.sLevelLoader.levels.Length 
            && LevelLoader.sLevelLoader.levels[levelIndex] != null)
        {
            n = LevelLoader.sLevelLoader.levels[levelIndex].tiles[nx, ny];
        }
        // A wall - the map's edge, a solid neighbour, the face of a diagonal, a secret door not yet found - is drawn in
        // the wall's brown; a drop to a floor more than 2 steps lower in a lighter brown, so that an open edge does not
        // read as a wall (the user's choice, 13 December 2026: it looked darker than the walls). The heights are those
        // a trap's platform has now, not the 0 the level's geometry gives its tile (fix 678).
        bool floorStep = t.MapFloorHeight - n.MapFloorHeight > 2;
        bool isSquare = t.type == 1 || (t.type is >= 6 and <= 9);
        // A secret door not yet found shows as wall, as the tile behind it is not drawn: with its door
        // left out of the test, as before, its side was an opening in the wall line.
        bool hidden = n.hidden;
        bool isWall;
        switch (dir)
        {
        case 0: // north
            isWall = y == 63 || n.type == 0 || (isSquare && (n.type == 4 || n.type == 5)) || hidden;
            break;
        case 1: // east
            isWall = x == 63 || n.type == 0 || (isSquare && (n.type == 2 || n.type == 4)) || hidden;
            break;
        case 2: // south
            isWall = y == 0 || n.type == 0 || (isSquare && (n.type == 2 || n.type == 3)) || hidden;
            break;
        default: // west
            isWall = x == 0 || n.type == 0 || (isSquare && (n.type == 3 || n.type == 5)) || hidden;
            break;
        }
        if (!isWall && !floorStep)
        {
            return;
        }
        Color line = isWall ? wall : ledge;
        switch (dir)
        {
        case 0: // north
            c[p + 960] *= line;
            c[p + 961] *= line;
            c[p + 962] *= line;
            break;
        case 1: // east
            c[p + 3] *= line;
            c[p + 323] *= line;
            c[p + 643] *= line;
            break;
        case 2: // south
            c[p - 320] *= line;
            c[p - 319] *= line;
            c[p - 318] *= line;
            break;
        case 3: // west
            c[p - 1] *= line;
            c[p + 319] *= line;
            c[p + 639] *= line;
            break;
        }
    }

    /// <summary>
    /// Draws a mapped tile, and on each neighbour not drawn and not solid the row or column of its own
    /// pixels that faces this tile: on a page of three pixels a tile, the neighbour's edge as the player
    /// sees it from here, a pixel past the tile, where the original draws a border instead (ShadeSide,
    /// AUTOMAP.C, UW.EXE 0x66377), the user's choice of 7 December 2026 (fix 733). Not kept in the save: drawing the page again from its mapped tiles gives the same pixels,
    /// from whichever side. A tile with a closed door gives its neighbours nothing (fix 731), and neither
    /// does a solid tile, which draws nothing itself, nor a diagonal tile through its wall (fix 738): the row
    /// is only ever beside the floor it is seen from.
    /// </summary>
    public void UpdateTile(Tile t, int levelIndex)
    {
        PaintTile(t, levelIndex, -1);
        if ((t.door != null && !t.door.isOpen) || levelIndex <= 0 || levelIndex >= LevelLoader.sLevelLoader.levels.Length
            || LevelLoader.sLevelLoader.levels[levelIndex] == null)
        {
            return;
        }
        for (int dir = 0; dir < 4; ++dir)
        {
            // dir 0, 1, 2, 3 = n, e, s, w, as DrawWall()
            if (!OpenSide(t.type, dir))
            {
                continue;
            }
            int nx = t.x + (dir == 1 ? 1 : 0) - (dir == 3 ? 1 : 0);
            int ny = t.y + (dir == 0 ? 1 : 0) - (dir == 2 ? 1 : 0);
            if (nx is < 0 or > 63 || ny is < 0 or > 63 || mapped[64 * ny + nx])
            {
                continue;
            }
            Tile n = LevelLoader.sLevelLoader.levels[levelIndex].tiles[nx, ny];
            if (n != null && n.type != 0 && !n.hidden)
            {
                PaintTile(n, levelIndex, (dir + 2) & 3);
            }
        }
    }

    /// <summary>
    /// Whether a tile of type <paramref name="type"/> is open toward <paramref name="dir"/> (0, 1, 2, 3 = n, e, s, w):
    /// every side of an open or sloped tile, the two sides of a diagonal that PaintTile() draws walls on, none of a
    /// solid tile. Levels mapped before the map drew only what the light shows (mod 970) have their solid tiles
    /// marked too: 1138 on level 1 of a game begun then.
    /// </summary>
    private static bool OpenSide(int type, int dir)
    {
        switch (type)
        {
        case 1:
        case 6:
        case 7:
        case 8:
        case 9:
            return true;
        case 2: // se
            return dir == 1 || dir == 2;
        case 3: // sw
            return dir == 2 || dir == 3;
        case 4: // ne
            return dir == 0 || dir == 1;
        case 5: // nw
            return dir == 0 || dir == 3;
        default:
            return false;
        }
    }

    /// <summary>
    /// Paints a tile's pixels: all of them and its walls with <paramref name="side"/> -1, or only the row or
    /// column on that side (0, 1, 2, 3 = n, e, s, w), without walls. A pixel already painted is left alone
    /// (Paint()), since the colours multiply what is there.
    /// </summary>
    private void PaintTile(Tile t, int levelIndex, int side)
    {
        bool whole = side < 0;
        int x = t.x;
        int y = t.y;

        Color fs = floor;

        // check for stairs up/down
        if (t.isStair)
        {
            fs = stairs;
        }
        
        // CRITICAL FIX: Use the correct level's floors array, not the currently loaded level
        // GetFloorTerrain() uses GetLevel() which returns the currently loaded level, not the tile's level
        ETerrainType floorTerrain;
        if (levelIndex > 0 && levelIndex < LevelLoader.sLevelLoader.levels.Length 
            && LevelLoader.sLevelLoader.levels[levelIndex] != null)
        {
            // Use the level index passed to UpdateTile, not the currently loaded level
            floorTerrain = (ETerrainType)UUTerrain.floors[LevelLoader.sLevelLoader.levels[levelIndex].floors[t.floorTexture]];
        }
        else
        {
            // Fallback to the old method if level isn't available
            floorTerrain = t.GetFloorTerrain();
        }
        
        switch (floorTerrain)
        {
        case ETerrainType.Water:
            fs = water;
            break;
        case ETerrainType.Lava:
            fs = lava;
            break;
        }
        
        int p = 960 * (y + 2) + 32 + 3 * x;
        
        switch (t.type)
        {
        case 0:
            // closed tile
            break;
        case 1:
        case 6:
        case 7:
        case 8:
        case 9:
            // the loose tile of level 6 is a bridge that hides what is under it: painted as one it gave itself away, so it
            // is left as floor, as on the original's map; every other bridge shows as one (the user's choice, 30 December 2026)
            if (t.bridge != null && !(t.bridge.levelIndex == 6 && t.bridge.objectIndex == 827))
            {
                fs = bridge;
                if (t.bridge.GetLookName() == "water")
                {
                    fs = water;
                }
            }
            // a door is a line across the tile's middle: a column facing east or west, a row facing north or south
            int doorLine = -1;
            if (t.door != null)
            {
                switch ((int)t.door.transform.eulerAngles.y)
                {
                    case 90:
                    case 270:
                        doorLine = 1;
                        break;
                    case 0:
                    case 180:
                        doorLine = 0;
                        break;
                }
            }
            for (int row = 0; row < 3; ++row)
            {
                for (int column = 0; column < 3; ++column)
                {
                    Color f = fs * Random.Range(0.8f, 1.0f);
                    if ((doorLine == 1 && column == 1) || (doorLine == 0 && row == 1))
                    {
                        f *= wall;
                    }
                    Paint(p, 320 * row + column, f, side);
                }
            }
            if (whole)
            {
                DrawWall(col, p, t, 0, x, y, levelIndex);
                DrawWall(col, p, t, 1, x, y, levelIndex);
                DrawWall(col, p, t, 2, x, y, levelIndex);
                DrawWall(col, p, t, 3, x, y, levelIndex);
            }
            break;
        case 4:
            // ne (open to ne)
            Paint(p, 2, wall, side);
            Paint(p, 321, wall, side);
            Paint(p, 322, fs, side);
            Paint(p, 640, wall, side);
            Paint(p, 641, fs, side);
            Paint(p, 642, fs, side);
            if (whole)
            {
                DrawWall(col, p, t, 1, x, y, levelIndex);
                DrawWall(col, p, t, 0, x, y, levelIndex);
            }
            break;
        case 5:
            // nw
            Paint(p, 0, wall, side);
            Paint(p, 320, fs, side);
            Paint(p, 321, wall, side);
            Paint(p, 640, fs, side);
            Paint(p, 641, fs, side);
            Paint(p, 642, wall, side);
            if (whole)
            {
                DrawWall(col, p, t, 0, x, y, levelIndex);
                DrawWall(col, p, t, 3, x, y, levelIndex);
            }
            break;
        case 2:
            // se
            Paint(p, 0, wall, side);
            Paint(p, 1, fs, side);
            Paint(p, 2, fs, side);
            Paint(p, 321, wall, side);
            Paint(p, 322, fs, side);
            Paint(p, 642, wall, side);
            if (whole)
            {
                DrawWall(col, p, t, 2, x, y, levelIndex);
                DrawWall(col, p, t, 1, x, y, levelIndex);
            }
            break;
        case 3:
            // sw
            Paint(p, 0, fs, side);
            Paint(p, 1, fs, side);
            Paint(p, 2, wall, side);
            Paint(p, 320, fs, side);
            Paint(p, 321, wall, side);
            Paint(p, 640, wall, side);
            if (whole)
            {
                DrawWall(col, p, t, 2, x, y, levelIndex);
                DrawWall(col, p, t, 3, x, y, levelIndex);
            }
            break;
        }
    }

    // Multiplies a pixel of the tile at p, offset 320 * row + column, by f: once, and only on the given side.
    private void Paint(int p, int offset, Color f, int side)
    {
        int row = offset / 320, column = offset % 320;
        if (side >= 0 && !(side == 0 ? row == 2 : side == 1 ? column == 2 : side == 2 ? row == 0 : column == 0))
        {
            return;
        }
        if (painted == null || painted.Length != col.Length)
        {
            painted = new bool[col.Length];
        }
        if (!painted[p + offset])
        {
            painted[p + offset] = true;
            col[p + offset] *= f;
        }
    }

    // The view the map is drawn from, shared by every page: the original keeps its grid between
    // frames and levels alike.
    private static readonly AutomapView view = new AutomapView();
    private static readonly int[] viewTypes = new int[64 * 64];
    private static readonly List<int> newlyDrawn = new List<int>();

    /// <summary>
    /// What a tile newly drawn on the map pays, in the remake's units, by dungeon level: what the
    /// original pays on average for exploring the level whole, divided by its walkable tiles. Nothing
    /// in the Void.
    /// </summary>
    /// <remarks>
    /// Ours, in place of the original's rule. The original pays count * level / 10 a view draw for the
    /// cells of a band 33 tiles wide around the view that it marks without drawing - rock and the tiles
    /// behind walls - truncated at every draw (UW.EXE 0x211c5, 0x21ebc), so it pays for what the player
    /// never sees, and nothing in the Void. Its average per level comes from that rule run on simulated
    /// explorations of every level with a torch, ten each: 169, 488, 838, 1115, 1553, 1937, 2248 and
    /// 2702 original units, about 11,050 for levels 1 to 8, here over the tiles of each level's largest
    /// connected region (2017, 1970, 1769, 1471, 1559, 1934, 2145, 1986), doubled for the remake's
    /// unit. Before, every tile paid 1 at any depth, the Void included: about 1000 original units a
    /// level, 8900 in all.
    /// </remarks>
    private static readonly float[] xpPerTile = { 0.0f, 0.17f, 0.50f, 0.95f, 1.52f, 1.99f, 2.00f, 2.10f, 2.72f, 0.0f };

    /// <summary>
    /// Draws on the map what the player's light shows close ahead, as the original does once a frame
    /// (AutomapView), and pays for every walkable tile newly drawn (xpPerTile). On level 9 the original's
    /// map is off for the whole stay (UW.EXE 0x80d16): nothing is drawn there.
    /// </summary>
    /// <remarks>
    /// A hidden tile, a secret door not yet found, is solid to the view, so the map never shows it
    /// as an opening; the original draws it like any open tile, which the user ruled a spoiler.
    /// And a closed door stops the map (BehindClosedDoor()): the original's view reads tile types only,
    /// so pressed against a cell's door the player had the cell behind drawn, a spoiler too.
    /// </remarks>
    public void Update(bool debugRevealMap)
    {
        int tileX = Tile.GetTileX(PlayerObject.Player.transform.position.x);
        int tileY = Tile.GetTileY(PlayerObject.Player.transform.position.z);
        int level = LevelLoader.sLevelLoader.loadedLevel;

        if (needsRedraw)
        {
            needsRedraw = false;
            Redraw(level);
        }

        // if you somehow get to a hidden tile, reveal it
        Tile pt = LevelLoader.GetTile(tileX, tileY);
        if (pt.hidden)
        {
            MapScreen.RevealTile(pt);
        }

        if (debugRevealMap)
        {
            for (int i = 0; i < 64 * 64; ++i)
            {
                if (!mapped[i])
                {
                    mapped[i] = true;
                    UpdateTile(LevelLoader.GetTile(i % 64, i / 64), level);
                }
            }
            bg.SetPixels(col);
            bg.Apply();
            return;
        }

        if (level == 9)
        {
            return;
        }

        for (int i = 0; i < 64 * 64; ++i)
        {
            Tile t = LevelLoader.GetTile(i % 64, i / 64);
            // A hidden tile already drawn was found: a save does not keep a found door, so a reload
            // hides it again, and the map would show a wall across a tile it draws.
            if (t.hidden && mapped[i])
            {
                MapScreen.RevealTile(t);
            }
            viewTypes[i] = t.hidden ? 0 : t.type;
        }
        int eyeX = Mathf.Clamp((int)(PlayerObject.Player.transform.position.x / Tile.xzScale * 256.0f), 0, 64 * 256 - 1);
        int eyeY = Mathf.Clamp((int)(PlayerObject.Player.transform.position.z / Tile.xzScale * 256.0f), 0, 64 * 256 - 1);
        int heading = Mathf.RoundToInt(PlayerObject.Player.transform.eulerAngles.y / 360.0f * 65536.0f) & 0xffff;

        newlyDrawn.Clear();
        doorEye = PlayerObject.Player.transform.position;
        view.Draw(viewTypes, eyeX, eyeY, heading, PlayerObject.ViewLightLevel(), mapped, newlyDrawn, behindClosedDoor);
        if (newlyDrawn.Count == 0)
        {
            return;
        }

        // Only walkable tiles are ever drawn.
        PlayerData.sData.mapTilesRevealed += newlyDrawn.Count;
        PlayerObject.AddExplorationXP(newlyDrawn.Count * xpPerTile[level]);

        foreach (int i in newlyDrawn)
        {
            UpdateTile(LevelLoader.GetTile(i % 64, i / 64), level);
        }
        bg.SetPixels(col);
        bg.Apply();
    }
    
    // The eye BehindClosedDoor() looks from, set before each view: one predicate for every frame.
    private static Vector3 doorEye;
    private static readonly System.Predicate<int> behindClosedDoor = BehindClosedDoor;

    /// <summary>
    /// Whether a closed door stands between the eye and the middle of the tile at <paramref name="index"/>:
    /// the line between them crosses the door's plane in its leaf or in a solid tile beside it. The
    /// door's own tile is never behind it. Ours: the
    /// original's view sees through doors (UW.EXE 0x2eefe, build_grid, VIEW3D.C, reads tile types only).
    /// </summary>
    private static bool BehindClosedDoor(int index)
    {
        float eyeX = doorEye.x, eyeZ = doorEye.z;
        int tx = index % 64, ty = index / 64;
        int ex = Tile.GetTileX(eyeX), ez = Tile.GetTileY(eyeZ);
        float toX = (tx + 0.5f) * Tile.xzScale, toZ = (ty + 0.5f) * Tile.xzScale;
        for (int y = Mathf.Min(ez, ty); y <= Mathf.Max(ez, ty); ++y)
        {
            for (int x = Mathf.Min(ex, tx); x <= Mathf.Max(ex, tx); ++x)
            {
                Door door = x == tx && y == ty ? null : LevelLoader.GetTile(x, y)?.door;
                if (door == null || door.isOpen)
                {
                    continue;
                }
                // The leaf lies across its tile, along x when the door faces north or south.
                bool alongX = Mathf.RoundToInt(door.transform.eulerAngles.y / 90.0f) % 2 == 0;
                float plane = alongX ? door.transform.position.z : door.transform.position.x;
                float from = alongX ? eyeZ : eyeX, to = alongX ? toZ : toX;
                if ((from - plane) * (to - plane) >= 0.0f)
                {
                    continue;
                }
                // Crossed in the door's own tile, through the leaf; or beside it, through the wall that
                // flanks the doorway, which the original's view lets a diagonal past once it is in the
                // doorway (fix 731, the user's test f.).
                float t = (plane - from) / (to - from);
                int at = Mathf.FloorToInt((alongX ? eyeX + t * (toX - eyeX) : eyeZ + t * (toZ - eyeZ)) / Tile.xzScale);
                if (at == (alongX ? x : y))
                {
                    return true;
                }
                Tile beside = alongX ? LevelLoader.GetTile(at, y) : LevelLoader.GetTile(x, at);
                if (beside == null || beside.type == 0 || beside.hidden)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static Color wall = new Color(0.8f, 0.6f, 0.6f);
    // the drop to a lower floor, the wall's brown a little lighter (DrawWall()); the user's tuning in play, 13 December 2026
    private static Color ledge = new Color(0.87f, 0.75f, 0.75f);
    private static Color water = new Color(0.6f, 0.8f, 1.0f);
    private static Color floor = Color.white;
    private static Color bridge = new Color(1.0f, 0.7f, 0.5f);
    private static Color lava = new Color(1.0f, 0.5f, 0.6f);
    private static Color stairs = new Color(0.7f, 0.5f, 0.5f);

    public Texture2D bg;
    internal Color[] col; // Internal: accessible within assembly but not exposed to Unity Inspector
    private Color[] blank; // the parchment as Init() leaves it, for Redraw()
    private bool[] painted; // the pixels a tile has painted since the parchment was last laid, not saved
    // the parchment's tone the page was made in (Parchment.Version)
    public int tintVersion;
    private bool needsRedraw; // wiped by Clear(), to be drawn from its mapped tiles
    
    public bool[] mapped = new bool[64 * 64];

    public List<MapNote> notes = new List<MapNote>();
}

[DefaultExecutionOrder(-50)]
public class MapScreen : MonoBehaviour
{
    private bool visible; // is the map screen visible?

    public static bool IsMapScreenVisible() => sMapScreen != null && sMapScreen.visible;

    /// <summary>Whether the map of <paramref name="level"/> shows tile (x, y): one the player has mapped there.</summary>
    public static bool IsMapped(int level, int x, int y)
    {
        MapPage page = sMapScreen != null && level >= 0 && level < sMapScreen.mapPages.Length ? sMapScreen.mapPages[level] : null;
        return page != null && x is >= 0 and < 64 && y is >= 0 and < 64 && page.mapped[64 * y + x];
    }

    /// <summary>
    /// Turns the open map to the level loaded, after the Cheats panel changed it. Not while a note
    /// or a line of the notebook is being written: it belongs to the page shown.
    /// </summary>
    public static void TurnToLoadedLevel()
    {
        if (sMapScreen == null || !sMapScreen.visible || sMapScreen.Writing)
            return;

        sMapScreen.selectedPage = LevelLoader.sLevelLoader.loadedLevel;
        sMapScreen.mapPage = sMapScreen.mapPages[sMapScreen.selectedPage];
    }

    /// <summary>Used by <see cref="SoftwareCursorOverlay"/> so the quill shares IMGUI depth with the software cursor.</summary>
    public static bool TryGetSoftwareCursorQuill(out Texture2D tex, out float guiX, out float guiY, out float drawWidth, out float drawHeight)
    {
        tex = null;
        guiX = guiY = 0f;
        drawWidth = drawHeight = 0f;
        if (sMapScreen == null || !sMapScreen.visible)
            return false;

        DataLoader dl = DataLoader.sDataLoader;
        if (dl?.mapCursorTex == null)
            return false;

        int idx = sMapScreen.Writing ? 14 : 12;
        if (idx < 0 || idx >= dl.mapCursorTex.Length || dl.mapCursorTex[idx] == null)
            return false;

        tex = dl.mapCursorTex[idx];
        guiX = sMapScreen.quillX;
        guiY = sMapScreen.quillY;
        drawWidth = 2f * tex.width;
        drawHeight = 2f * tex.height;
        return true;
    }

    public Font font;
    public Texture2D[] mapPin; // Array of 8 directional textures: N, NE, E, SE, S, SW, W, NW

    // the middle of the sword in each picture of mapPin, measured once (SwordMiddle())
    private Vector2[] swordMiddles;

    /// <summary>
    /// The middle of the sword drawn in the picture mapPin[<paramref name="index"/>], in its pixels from the bottom left:
    /// the middle of the box around its opaque pixels, read once. The picture's own middle if it cannot be read.
    /// </summary>
    private Vector2 SwordMiddle(int index)
    {
        if (swordMiddles == null || swordMiddles.Length != mapPin.Length)
        {
            swordMiddles = new Vector2[mapPin.Length];
            for (int i = 0; i < mapPin.Length; ++i)
            {
                swordMiddles[i] = new Vector2(-1.0f, -1.0f);
            }
        }
        if (swordMiddles[index].x < 0.0f)
        {
            Texture2D pin = mapPin[index];
            Vector2 middle = new Vector2(pin.width / 2.0f, pin.height / 2.0f);
            try
            {
                Color[] pixels = UiScale.ReadPixels(pin);
                int minX = pin.width, maxX = -1, minY = pin.height, maxY = -1;
                for (int y = 0; y < pin.height; ++y)
                {
                    for (int x = 0; x < pin.width; ++x)
                    {
                        if (pixels[y * pin.width + x].a > 0.0f)
                        {
                            minX = Mathf.Min(minX, x);
                            maxX = Mathf.Max(maxX, x);
                            minY = Mathf.Min(minY, y);
                            maxY = Mathf.Max(maxY, y);
                        }
                    }
                }
                if (maxX >= 0)
                {
                    middle = new Vector2((minX + maxX + 1) / 2.0f, (minY + maxY + 1) / 2.0f);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[MapScreen] {pin.name} cannot be read, the marker is centred on its picture: {e.Message}");
            }
            swordMiddles[index] = middle;
        }
        return swordMiddles[index];
    }

    // the page enlarged by whole steps, as the setting Pixel art says (UiScale.PixelArtTexture())
    private readonly UiScale.PixelArtCanvas pageCanvas = new UiScale.PixelArtCanvas();

    public Texture2D[] legendIcons;
    public Texture2D[] mouseLegendIcons;
    /// <summary>The d-pad's left and right, for the pad legend's Next note.</summary>
    public Texture2D dPadLeftRightIcon;

    private int quillX;
    private int quillY;
    // what the stick moved the quill by and the whole pixels have not taken yet, so a light touch still moves it
    private float quillRestX, quillRestY;
    // where the quill took hold of the note being written, in map pixels from its start, so the note does not jump to the quill
    private float grabX, grabY;
    // every note drawn on the page, with the screen rectangle of its text: the whole text selects it
    private readonly Dictionary<MapNote, Rect> noteRects = new Dictionary<MapNote, Rect>();

    // The pad's quill: at full tilt it crosses the screen's width in this many seconds, whatever the frame rate
    // and the resolution; nothing below the dead zone, and beyond it the speed is the tilt's share of the full one.
    private const float QuillCrossSeconds = 1.5f;
    private const float QuillDeadZone = 0.15f;
    private MapNote currentNote;
    private MapNote highlightedNote;
    private string initialNoteText; // Track initial note text when editing starts
    private float initialNoteX, initialNoteY; // and its place, which a cancel gives back
    private bool isNewNote; // Track if currentNote is a newly created note

    // page 0 is the notebook's, 1 to 9 the levels', 10 to 20 for notes only
    private MapPage[] mapPages = new MapPage[21];
    private MapPage mapPage;

    private readonly MapNotebook notebook = new MapNotebook();

    /// <summary>A note or a line of the notebook is being written.</summary>
    private bool Writing => currentNote != null || notebook.Writing;

    private int selectedPage;

    private static MapScreen sMapScreen;

    private static Color textColor = new Color(0.2f, 0.1f, 0.1f);
    private static Color highlightedTextColor = new Color(1.0f, 0.6f, 0.4f);

    private bool awaitingCloseAButtonRelease;

    // The pad's Notebook is held, by default on the Map's button: the press opens the map on the level, and held this
    // long it turns to the notebook (the user's, 22 November 2026); the time the press came, or -1.
    private const float NotebookHoldSeconds = 0.5f;
    private float notebookHeldSince = -1f;

    private static bool MapKeyboardOverlayActive()
    {
        if (KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible())
            return true;
        if (PlayerObject.Player != null
            && (PlayerObject.Player.controlsDisabled & EControlMask.Keyboard) > 0)
            return true;
        // Note editor shows the keyboard from OnGUI after Update; block map Esc until the note is cleared.
        return sMapScreen != null && sMapScreen.Writing;
    }

    private void TryEraseHighlightedMapNote()
    {
        if (selectedPage == MapNotebook.Page)
        {
            notebook.EraseHovered();
            return;
        }
        if (highlightedNote == null)
            return;
        mapPage.notes.Remove(highlightedNote);
        highlightedNote = null;
    }

    /// <summary>
    /// How far the pad's stick moves the quill in this frame, in screen pixels: by time, not by frame, and
    /// in proportion to the screen, so it feels the same at any frame rate and on any monitor.
    /// </summary>
    private static Vector2 QuillStep(Vector2 stick, float deltaTime)
    {
        float tilt = stick.magnitude;
        if (tilt <= QuillDeadZone)
        {
            return Vector2.zero;
        }
        // 30% of the tilt is 30% of the speed (the user's, 9 November 2026)
        float speed = Mathf.Min(1f, tilt) * Screen.width / QuillCrossSeconds;
        // a stall of the game is not a leap of the quill
        return stick / tilt * speed * Mathf.Min(deltaTime, 0.1f);
    }

    /// <summary>
    /// Where a note's text is on the screen, a little margin around it, as the last drawing measured it; before
    /// that, a small box at its start.
    /// </summary>
    private Rect NoteRect(MapNote note)
    {
        if (noteRects.TryGetValue(note, out Rect r))
        {
            return r;
        }
        return new Rect(note.x * Screen.width / 320.0f, note.y * Screen.height / 200.0f, 8.0f * Screen.width / 320.0f,
            4.0f * Screen.height / 200.0f);
    }

    /// <summary>The note whose text the quill is on; of two, the one whose middle is nearer.</summary>
    private MapNote NoteUnderQuill()
    {
        MapNote best = null;
        float bestDistance = float.MaxValue;
        Vector2 quill = new Vector2(quillX, quillY);
        foreach (MapNote note in mapPage.notes)
        {
            Rect r = NoteRect(note);
            if (r.Contains(quill))
            {
                float distance = (r.center - quill).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = note;
                }
            }
        }
        return best;
    }

    // a note's line, for the reading order: the height of its text in map pixels
    private const float NoteLineHeight = 5.0f;

    /// <summary>Top to bottom by line, then left to right.</summary>
    private static int ReadingOrder(MapNote a, MapNote b)
    {
        int line = Mathf.RoundToInt(a.y / NoteLineHeight).CompareTo(Mathf.RoundToInt(b.y / NoteLineHeight));
        return line != 0 ? line : a.x.CompareTo(b.x);
    }

    /// <summary>
    /// The pad's d-pad left and right: the quill to the middle of the previous or next note of the page in
    /// reading order, from the note it is on, or from where it is; round from the last to the first.
    /// </summary>
    private void JumpToNote(int direction)
    {
        List<MapNote> notes = new List<MapNote>(mapPage.notes);
        if (notes.Count == 0)
        {
            return;
        }
        notes.Sort(ReadingOrder);

        int index;
        MapNote from = NoteUnderQuill();
        if (from != null)
        {
            index = (notes.IndexOf(from) + direction + notes.Count) % notes.Count;
        }
        else
        {
            MapNote here = new MapNote { x = quillX * 320.0f / Screen.width, y = quillY * 200.0f / Screen.height };
            index = direction > 0
                ? notes.FindIndex(n => ReadingOrder(n, here) > 0)
                : notes.FindLastIndex(n => ReadingOrder(n, here) < 0);
            if (index < 0)
            {
                index = direction > 0 ? 0 : notes.Count - 1;
            }
        }

        Rect r = NoteRect(notes[index]);
        quillX = Mathf.RoundToInt(r.center.x);
        quillY = Mathf.RoundToInt(r.center.y);
        quillRestX = 0f;
        quillRestY = 0f;
    }

    private Rect MapLevelCornerRectUp()
    {
        float xs = Screen.width / 320f;
        float ys = Screen.height / 200f;
        const float rw = 36f;
        const float rh = 30f;
        return new Rect(Screen.width - rw * xs - 2f * xs, 2f * ys, rw * xs, rh * ys);
    }

    private Rect MapLevelCornerRectDown()
    {
        float xs = Screen.width / 320f;
        float ys = Screen.height / 200f;
        const float rw = 36f;
        const float rh = 30f;
        float h = rh * ys;
        return new Rect(Screen.width - rw * xs - 2f * xs, Screen.height - h - 2f * ys, rw * xs, h);
    }

    /// <summary>Top/bottom parchment corner arrows: previous/next map page (mouse). Gamepad still uses d-pad.
    /// Clicks on a corner hitbox always consume LMB so they never fall through to note placement (e.g. level 1 up arrow).</summary>
    private bool TryConsumeMapLevelCornerClick(Vector2 guiMouse)
    {
        if (Writing)
            return false;
        if (MapLevelCornerRectUp().Contains(guiMouse))
        {
            if (selectedPage > MapNotebook.Page)
            {
                --selectedPage;
                mapPage = mapPages[selectedPage];
            }
            return true;
        }
        if (MapLevelCornerRectDown().Contains(guiMouse))
        {
            if (selectedPage < mapPages.Length - 1)
            {
                ++selectedPage;
                mapPage = mapPages[selectedPage];
            }
            return true;
        }
        return false;
    }

    private void TryApplyMapPrimaryAction()
    {
        if (MapKeyboardOverlayActive())
            return;

#if UNITY_EDITOR
        FillCheatsTeleportTile();
#endif

        if (selectedPage == MapNotebook.Page)
        {
            if (QuillOnCloseButton())
                awaitingCloseAButtonRelease = true;
            else
                notebook.PrimaryAction();
            return;
        }

        if (highlightedNote != null)
        {
            currentNote = highlightedNote;
            initialNoteText = currentNote.note;
            initialNoteX = currentNote.x;
            initialNoteY = currentNote.y;
            isNewNote = false;
            highlightedNote = null;
            // The note comes off the page onto the quill, and shows it: it keeps its place across, and drops so that
            // the top of its text (drawn 10 pixels above its y) sits on the quill's tip, and one screen pixel more,
            // so that it always moves; never upward (the user's, 9 November 2026). From there it moves only as far
            // as the quill moves.
            grabX = quillX * 320.0f / Screen.width - currentNote.x;
            grabY = Mathf.Min(quillY * 200.0f / Screen.height - currentNote.y, -10.0f * 200.0f / Screen.height)
                - 200.0f / Screen.height;
#if UNITY_EDITOR
            EditorApplication.ExecuteMenuItem("Window/General/Game");
#endif
            return;
        }

        if (currentNote == null)
        {
            if (QuillOnCloseButton())
                awaitingCloseAButtonRelease = true;
            else
            {
                // a new note starts at the quill's tip
                currentNote = new MapNote { x = quillX * 320.0f / Screen.width, y = quillY * 200.0f / Screen.height };
                grabX = 0f;
                grabY = 0f;
                initialNoteText = "";
                isNewNote = true;
                mapPage.notes.Add(currentNote);
            }

            return;
        }

        if (currentNote.note.Length == 0)
            mapPage.notes.Remove(currentNote);

        currentNote = null;
    }

    /// <summary>The quill's tip on the page's Close button.</summary>
    private bool QuillOnCloseButton()
    {
        Rect closeButton = new Rect(269, 151, 37, 23);
        int qx = quillX * 320 / Screen.width;
        int qy = quillY * 200 / Screen.height;
        return closeButton.Contains(new Vector2(qx, qy));
    }

    /// <summary>The quill's tip in map pixels, 320 x 200 from the top left.</summary>
    private Vector2 QuillOnMap()
    {
        return new Vector2(quillX * 320.0f / Screen.width, quillY * 200.0f / Screen.height);
    }

    /// <summary>The quill to a point of the page, in map pixels.</summary>
    private void PutQuill(Vector2 mapPoint)
    {
        quillX = Mathf.Clamp(Mathf.RoundToInt(mapPoint.x * Screen.width / 320.0f), 0, Screen.width);
        quillY = Mathf.Clamp(Mathf.RoundToInt(mapPoint.y * Screen.height / 200.0f), 0, Screen.height);
        quillRestX = 0f;
        quillRestY = 0f;
    }
    
#if UNITY_EDITOR
    /// <summary>
    /// The tile under the quill's tip, written into the Cheats panel's teleport boxes for its Go
    /// button. A page is 320 x 200 with row 0 at the bottom, and tile (x, y) covers the 3 x 3
    /// pixels from column 32 + 3x and row 6 + 3y, as UpdateTile() draws it. The tile is the one on
    /// the page shown; Go teleports on the level loaded.
    /// </summary>
    private void FillCheatsTeleportTile()
    {
        if (Cheats.sCheats == null)
            return;

        float px = quillX * 320.0f / Screen.width;
        float py = 200.0f - quillY * 200.0f / Screen.height;
        int tileX = Mathf.FloorToInt((px - 32.0f) / 3.0f);
        int tileY = Mathf.FloorToInt((py - 6.0f) / 3.0f);
        if (tileX >= 0 && tileX < 64 && tileY >= 0 && tileY < 64)
            Cheats.sCheats.SetTeleportTile(tileX, tileY);
    }
#endif

    public void Start()
    {
        if (DataLoader.sDataLoader != null && DataLoader.sDataLoader.palettes[1].colors.Length > 0)
        {
            quillX = Screen.width / 2;
            quillY = Screen.height / 2;

            // page 0 is the notebook's blank parchment
            for (int i = 0; i < mapPages.Length; ++i)
            {
                mapPages[i] = new MapPage();
                mapPages[i].Init();
            }
            notebook.font = font;
            selectedPage = LevelLoader.sLevelLoader.loadedLevel;
            mapPage = mapPages[selectedPage];

            sMapScreen = this;
        }
    }
    
    public void Update()
    {
        // Guard against no level loaded yet
        if (LevelLoader.sLevelLoader.loadedLevel == 0 
            || LevelLoader.GetLevel() == null)
        {
            return;
        }
        if (SmallWindowWarning.BlocksInput)
        {
            // the small-window warning is modal: nothing here answers until it is closed and its keys let go
            return;
        }
        
        // The screens that close the map, and those it may not open over: the yes/no question and the sleep (they read
        // the pad and the keys behind it), the on-screen keyboard (the map's own notes write on it, so it does not
        // close the map) and the small-window warning (fix 466).
        const EControlMask closesMap = EControlMask.Conversation | EControlMask.Cutscene | EControlMask.Flute
            | EControlMask.RoamingSight | EControlMask.EnterMoongate | EControlMask.HowMany | EControlMask.SaveLoad
            | EControlMask.RepairDialog | EControlMask.Resting;
        EControlMask disabled = PlayerObject.Player.controlsDisabled;
        bool mapDisabled = (disabled & (closesMap | EControlMask.Keyboard | EControlMask.Warning)) != 0;
        if ((disabled & closesMap) != 0 && visible)
        {
            // a real close, the Map mask given back: hidden, it kept the player from walking and from the game menu.
            // The clock is the new screen's.
            CloseMapInternal(restoreTime: false);
        }
        
        Map map = Inventory.sInv != null
            ? Inventory.sInv.FindObjectInInventory(EObjectType.Map) as Map
            : null;
        // the notebook's key opens the map on its page, turns the open map to it, and closes it from there
        bool notebookKey = GameInput.KeyPressedThisFrame(GameActions.KeysWorld.Notebook);
        bool notebookHeld = false;
        if (notebookHeldSince >= 0f)
        {
            if (!GameActions.PadWorld.Notebook.IsPressed())
            {
                notebookHeldSince = -1f;
            }
            else if (Time.unscaledTime - notebookHeldSince >= NotebookHoldSeconds)
            {
                notebookHeld = true;
                notebookHeldSince = -1f;
            }
        }
        bool toNotebook = notebookKey || notebookHeld;
        bool wasVisible = visible;
        // on the notebook, the map's own key turns back to the level (the user's, 22 November 2026); Esc and the pad's
        // Back still close
        bool mapKey = GameActions.PadMap.Close.WasPressedThisFrame() || GameInput.KeyPressedThisFrame(GameActions.KeysMap.Close);
        if (!visible
            && !mapDisabled
            && (map != null || Cheats.sCheats.mapWithoutMap)
            && (GameActions.PadWorld.Map.WasPressedThisFrame()
                || GameInput.KeyPressedThisFrame(GameActions.KeysWorld.Map)
                || toNotebook
                || (map != null && map.popUpMap)))
        {
            if (map != null)
            {
                map.popUpMap = false;
            }

            PlayerObject.DisableControls(EControlMask.Map, true);
            Time.timeScale = 0.0f;
            visible = true;
            RedrawMovedFloors();

            StatsPanel.sStatsPanel?.Hide();
            
            // Switch to map music
            Music.EnterMapScreen();
            
            if (toNotebook)
            {
                TurnToNotebook();
            }
            else
            {
                TurnToLevel();
            }
        }
        else if (visible && !MapKeyboardOverlayActive() && mapKey && selectedPage == MapNotebook.Page)
        {
            TurnToLevel();
        }
        else if (visible
                 && !MapKeyboardOverlayActive()
                 && (GameActions.PadMap.Close.WasPressedThisFrame()
                     || GameInput.EscapePressedThisFrame()
                     || GameInput.KeyPressedThisFrame(GameActions.KeysMap.Close)
                     || GameActions.PadMap.Back.WasReleasedThisFrame()
                     || (awaitingCloseAButtonRelease && GameActions.PadMap.Select.WasReleasedThisFrame())
                     || (awaitingCloseAButtonRelease
                         && GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
                         && (GameInput.CurrentMouse?.leftButton.wasReleasedThisFrame ?? false))
                     || (notebookKey && selectedPage == MapNotebook.Page)))
        {
            CloseMapInternal();
        }
        else if (visible && !MapKeyboardOverlayActive() && toNotebook && selectedPage != MapNotebook.Page)
        {
            TurnToNotebook();
        }
        if (!wasVisible && GameActions.PadWorld.Notebook.WasPressedThisFrame())
        {
            notebookHeldSince = Time.unscaledTime;
        }

        if (visible)
        {
            // If a mouse is plugged in, Mouse.current is non-null even when using a gamepad — follow the
            // active scheme so the stick still moves the quill when LastActiveDevice is Gamepad.
            if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
                && GameInput.CurrentMouse != null)
            {
                Vector2 mp = GameInput.CurrentMouse.position.ReadValue();
                quillX = Mathf.Clamp((int)mp.x, 0, Screen.width);
                quillY = Mathf.Clamp(Screen.height - (int)mp.y, 0, Screen.height);
            }
            else
            {
                Vector2 stick = new Vector2(GameActions.PadMap.QuillX.ReadValue<float>(), GameActions.PadMap.QuillY.ReadValue<float>());
                Vector2 step = QuillStep(stick, Time.unscaledDeltaTime);
                quillRestX += step.x;
                quillRestY -= step.y;
                int dx = (int)quillRestX;
                int dy = (int)quillRestY;
                quillRestX -= dx;
                quillRestY -= dy;
                quillX = Mathf.Clamp(quillX + dx, 0, Screen.width);
                quillY = Mathf.Clamp(quillY + dy, 0, Screen.height);
            }

            bool onNotebook = selectedPage == MapNotebook.Page;
            if (onNotebook)
            {
                bool mouse = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard && GameInput.CurrentMouse != null;
                float wheel = mouse ? GameInput.CurrentMouse.scroll.ReadValue().y : 0f;
                notebook.Update(QuillOnMap(), wheel, !mouse, Time.unscaledDeltaTime);
            }

            if (!MapKeyboardOverlayActive())
            {
                if (GameActions.PadMap.NextNote.WasPressedThisFrame())
                {
                    if (onNotebook)
                        PutQuill(notebook.Jump(1, QuillOnMap()));
                    else
                        JumpToNote(1);
                }
                else if (GameActions.PadMap.PreviousNote.WasPressedThisFrame())
                {
                    if (onNotebook)
                        PutQuill(notebook.Jump(-1, QuillOnMap()));
                    else
                        JumpToNote(-1);
                }
            }

            highlightedNote = currentNote == null ? NoteUnderQuill() : null;

            bool keyboardActive = MapKeyboardOverlayActive();

            if (!keyboardActive && (highlightedNote != null || onNotebook) && GameActions.PadMap.EraseNote.WasPressedThisFrame())
                TryEraseHighlightedMapNote();

            if (!keyboardActive && GameActions.PadMap.Select.WasPressedThisFrame())
                TryApplyMapPrimaryAction();

            if (!keyboardActive
                && GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard
                && GameInput.CurrentMouse != null)
            {
                if (GameInput.CurrentMouse.rightButton.wasPressedThisFrame)
                    TryEraseHighlightedMapNote();
                if (GameInput.CurrentMouse.leftButton.wasPressedThisFrame)
                {
                    if (!KeyboardGUI.ConsumeMapPrimaryClickSuppression())
                    {
                        Vector2 guiMouse = GuiInput.ScreenToGuiMouse(GameInput.CurrentMouse.position.ReadValue());
                        if (!TryConsumeMapLevelCornerClick(guiMouse))
                            TryApplyMapPrimaryAction();
                    }
                }
            }
            if (currentNote != null)
            {
                if (isNewNote && GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
                {
                    // A new note begun with the mouse stays where it was clicked: the pointer goes on moving while
                    // the text is written, to the on-screen keys too, and the note landed wherever it was at the
                    // confirm (the user's, 26 December 2026). The hold follows the pointer instead, so that the
                    // pad's stick, if it takes over, moves the note from where it is.
                    grabX = quillX * 320.0f / Screen.width - currentNote.x;
                    grabY = quillY * 200.0f / Screen.height - currentNote.y;
                }
                else
                {
                    // a note picked up moves with the quill, the only way to move one; with the pad a new one too
                    currentNote.x = quillX * 320.0f / Screen.width - grabX;
                    currentNote.y = quillY * 200.0f / Screen.height - grabY;
                }
            }
            else if (notebook.Writing)
            {
                // the page stays while a line of the notebook is written
            }
            else if (GameActions.PadMap.PreviousPage.WasPressedThisFrame() && selectedPage > MapNotebook.Page)
            {
                --selectedPage;
                mapPage = mapPages[selectedPage];
            }
            else if (GameActions.PadMap.NextPage.WasPressedThisFrame() && selectedPage < mapPages.Length - 1)
            {
                ++selectedPage;
                mapPage = mapPages[selectedPage];
            }
        }

        mapPages[LevelLoader.sLevelLoader.loadedLevel].Update(Cheats.sCheats.revealMap);
    }

    /// <summary>The open map to the level the player is on, the quill near the player.</summary>
    private void TurnToLevel()
    {
        selectedPage = LevelLoader.sLevelLoader.loadedLevel;
        mapPage = mapPages[selectedPage];

        // move the quill near the player
        float xScale = Screen.width / 320.0f;
        float yScale = Screen.height / 200.0f;
        quillX = (int) (xScale * (32 + PlayerObject.Player.transform.position.x));
        quillY = Screen.height - (int) (yScale * (9 + PlayerObject.Player.transform.position.z));
        quillRestX = 0f;
        quillRestY = 0f;
    }

    /// <summary>The open map to the notebook's page, the quill on its empty line, ready to write a new one.</summary>
    private void TurnToNotebook()
    {
        selectedPage = MapNotebook.Page;
        mapPage = mapPages[selectedPage];
        PutQuill(notebook.AddLinePoint());
    }

    /// <summary>Called when Esc/M requests closing the map from keyboard (same as gamepad close).</summary>
    /// <param name="ignoreMapNoteGuard">Use when forcing the map closed (e.g. stats pin) even during note edit.</param>
    public static void RequestCloseFromKeyboard(bool ignoreMapNoteGuard = false)
    {
        if (sMapScreen == null || !sMapScreen.visible)
            return;
        if (!ignoreMapNoteGuard && sMapScreen.Writing)
            return;
        if (KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible())
            return;
        if ((PlayerObject.Player.controlsDisabled & EControlMask.Keyboard) != 0)
            return;
        sMapScreen.CloseMapInternal();
    }

    private void CloseMapInternal(bool restoreTime = true)
    {
        if (!visible)
            return;

        awaitingCloseAButtonRelease = false;

        if (currentNote != null)
        {
            if (currentNote.note.Length == 0)
            {
                mapPage.notes.Remove(currentNote);
            }
            currentNote = null;
        }
        notebook.StopWriting();
        highlightedNote = null;

        PlayerObject.DisableControls(EControlMask.Map, false);
        if (restoreTime)
        {
            Time.timeScale = 1.0f;
        }
        visible = false;

        Music.ExitMapScreen();
    }

    /// <summary>
    /// A trap moved a floor of the level: its page is drawn again when the map is next opened, once for any number of
    /// moves, so that the lines of tall edges follow the floors (fix 678). A tile drawn again alone, as before, lost
    /// the lines its neighbours had drawn on it and darkened those it drew on them (fix 550).
    /// </summary>
    public static void FloorMoved(int levelIndex)
    {
        if (sMapScreen != null && sMapScreen.mapPages != null && levelIndex >= 1 && levelIndex < sMapScreen.mapPages.Length
            && sMapScreen.mapPages[levelIndex] != null)
        {
            sMapScreen.mapPages[levelIndex].floorsMoved = true;
        }
    }

    private void RedrawMovedFloors()
    {
        for (int i = 1; i < mapPages.Length && i < LevelLoader.sLevelLoader.levels.Length; ++i)
        {
            if (mapPages[i] != null && mapPages[i].floorsMoved && LevelLoader.sLevelLoader.levels[i] != null)
            {
                mapPages[i].Redraw(i);
            }
        }
    }

    /// <summary>
    /// A secret door found: the tile is no longer hidden, and the page is drawn again, so the tiles
    /// around it drawn so far lose the wall they showed towards it.
    /// </summary>
    public static void RevealTile(Tile t)
    {
        t.hidden = false;
        if (sMapScreen != null)
        {
            int level = LevelLoader.sLevelLoader.loadedLevel;
            sMapScreen.mapPages[level].Redraw(level);
        }
    }

    private void DrawLegend(Texture2D[] icons, string[] labels, GUIStyle labelStyle)
    {
        float w = 32.0f * Screen.width / 320;
        float x = Screen.width - w;
        float k = labelStyle.fontSize;
        if (icons != null && labels != null && icons.Length == labels.Length)
        {
            for (int i = 0; i < icons.Length; ++i)
            {
                if (icons[i] != null)
                {
                    float y = 0.6f * Screen.height + 1.2f * k * i;
                    GUI.DrawTexture(new Rect(x - 1.2f * k, y, k, k), icons[i]);
                    GUI.Label(new Rect(x, y - k / 6, w, k), labels[i], labelStyle);
                }
            }
        }
    }

    /// <summary>
    /// The pad's legend from the buttons the map's actions are on now, in the style of the pad in use: it drew the
    /// prefab's Xbox pictures whatever the bindings and the prompts (fix 473). A d-pad pair still on its two directions
    /// keeps its picture.
    /// </summary>
    private void DrawPadLegend(GUIStyle labelStyle)
    {
        PadGlyphs.Remember(legendIcons ?? new Texture2D[0]);
        GameActions.PadMapActions m = GameActions.PadMap;
        Texture2D pages = legendIcons != null && legendIcons.Length == 4 ? legendIcons[2] : null;
        int line = 0;
        bool onNotebook = selectedPage == MapNotebook.Page;
        DrawPadLegendLine(line++, onNotebook ? "Tick or write" : "Make note", null, labelStyle, m.Select);
        DrawPadLegendLine(line++, onNotebook ? "Erase line" : "Erase note", null, labelStyle, m.EraseNote);
        DrawPadLegendLine(line++, onNotebook ? "Next line" : "Next note",
            DPadPair(m.PreviousNote, m.NextNote, "left", "right", dPadLeftRightIcon), labelStyle, m.PreviousNote, m.NextNote);
        DrawPadLegendLine(line++, "Change level", DPadPair(m.PreviousPage, m.NextPage, "up", "down", pages), labelStyle,
            m.PreviousPage, m.NextPage);
        DrawPadLegendLine(line, "Close map", null, labelStyle, m.Back);
    }

    /// <summary>The d-pad's picture for two actions still on its two opposite directions, or null.</summary>
    private static Texture2D DPadPair(UnityEngine.InputSystem.InputAction first, UnityEngine.InputSystem.InputAction second,
        string firstDirection, string secondDirection, Texture2D picture)
    {
        return GameBindings.PadPath(first) == "<Gamepad>/dpad/" + firstDirection
            && GameBindings.PadPath(second) == "<Gamepad>/dpad/" + secondDirection ? picture : null;
    }

    /// <summary>A line of the pad's legend: a picture, or the buttons of its actions drawn as the pack draws them.</summary>
    private void DrawPadLegendLine(int line, string label, Texture2D picture, GUIStyle labelStyle,
        params UnityEngine.InputSystem.InputAction[] actions)
    {
        float w = 32.0f * Screen.width / 320;
        float x = Screen.width - w;
        float k = labelStyle.fontSize;
        float y = 0.6f * Screen.height + 1.2f * k * line;
        if (picture != null)
        {
            GUI.DrawTexture(new Rect(x - 1.2f * k, y, k, k), picture);
        }
        else
        {
            for (int i = 0; i < actions.Length; ++i)
            {
                PadGlyphs.DrawBound(new Rect(x - 1.2f * k * (actions.Length - i), y, k, k), actions[i]);
            }
        }
        GUI.Label(new Rect(x, y - k / 6, w, k), label, labelStyle);
    }

    /// <summary>One line of the legend whose control has no picture: its name on the grey pad key, where the pictures go.</summary>
    private void DrawPadKeyLegend(string control, string label, GUIStyle labelStyle)
    {
        float w = 32.0f * Screen.width / 320;
        float x = Screen.width - w;
        float k = labelStyle.fontSize;
        float y = 0.6f * Screen.height;
        GUIStyle name = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter };
        name.normal.textColor = Color.white;
        float keyWidth = Mathf.Max(k, name.CalcSize(new GUIContent(control)).x + 0.7f * k);
        HintBar.DrawPadKey(new Rect(x - 0.2f * k - keyWidth, y, keyWidth, k), control, name);
        GUI.Label(new Rect(x, y - k / 6, w, k), label, labelStyle);
    }

    /// <summary>
    /// Where the on-screen keyboard goes while a note or a line of the notebook is written, in screen pixels: near the
    /// quill, on the other side of it from the middle of the screen, so that it does not cover what is written.
    /// </summary>
    private Vector2 KeyboardNearQuill()
    {
        float quillScreenX = quillX;
        float quillScreenY = quillY;

        float screenCenterX = Screen.width / 2.0f;
        float screenCenterY = Screen.height / 2.0f;

        // Keyboard panel dimensions, in reference pixels
        float panelWidth = KeyboardGUI.PanelWidth;
        float panelHeight = KeyboardGUI.PanelHeight;

        // Position keyboard on opposite side of quill from center
        float keyboardX, keyboardY;

        if (quillScreenX < screenCenterX)
        {
            // Quill is left of center, position keyboard to the right of quill
            keyboardX = quillScreenX + UiScale.S(50); // Offset to the right of quill
        }
        else
        {
            // Quill is right of center, position keyboard to the left of quill
            keyboardX = quillScreenX - UiScale.S(panelWidth + 50); // Offset to the left of quill (the keyboard is at the interface scale)
        }

        if (quillScreenY < screenCenterY)
        {
            // Quill is above center, position keyboard below quill
            keyboardY = quillScreenY + UiScale.S(50); // Offset below quill
        }
        else
        {
            // Quill is below center, position keyboard above quill
            keyboardY = quillScreenY - UiScale.S(panelHeight + 50); // Offset above quill
        }
        return new Vector2(keyboardX, keyboardY);
    }

    public void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.Map;

        if (visible)
        {
            Rect mapRect = PlayerObject.Player.mainCamera.pixelRect;
            GuiInput.RegisterBlockingRect(mapRect);
            if (mapPage.tintVersion != Parchment.Version)
            {
                mapPage.Retint(selectedPage);
            }

            GUI.DrawTexture(mapRect, UiScale.PixelArtTexture(mapPage.bg, mapRect.width, mapRect.height, pageCanvas));

            float xScale = Screen.width / 320.0f;
            float yScale = Screen.height / 200.0f;

            // the player icon showing facing direction
            if (selectedPage == LevelLoader.sLevelLoader.loadedLevel)
            {
                float playerYaw = PlayerObject.Player.transform.eulerAngles.y;
                int directionIndex = (int)((playerYaw + 22.5f) / 45.0f) % 8;
                
                if (mapPin != null && mapPin.Length > directionIndex && mapPin[directionIndex] != null)
                {
                    Texture2D pin = mapPin[directionIndex];
                    float newPinWidth = xScale * pin.width;
                    float newPinHeight = yScale * pin.height;

                    // the sword's own middle on the player, not the picture's: the picture's middle is by the hilt, and
                    // the point lay 3.5 page pixels ahead, more than the whole tile just drawn (fix 739, the user's
                    // choice of 8 December 2026)
                    Vector2 middle = SwordMiddle(directionIndex);
                    float px = xScale * (32 + PlayerObject.Player.transform.position.x - middle.x);
                    float py = yScale * (6 + PlayerObject.Player.transform.position.z - middle.y) + newPinHeight;

                    GUI.DrawTexture(new Rect(px, Screen.height - py, newPinWidth, newPinHeight),
                        UiScale.PixelArtTexture(pin, newPinWidth, newPinHeight));
                }
            }

            GUIStyle style = new GUIStyle { font = font, normal = { textColor = textColor }, fontSize = 10 * Screen.height / 200, fontStyle = FontStyle.Italic };

            string pageName = selectedPage == MapNotebook.Page ? "Notebook" : $"Level {selectedPage}";
            GUI.Label(new Rect(255.0f / 320.0f * Screen.width, 7.0f / 200.0f * Screen.height, style.fontSize, style.fontSize), pageName, style);

            style.fontStyle = FontStyle.Normal;
            style.fontSize = 5 * Screen.height / 200;

            {
                if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
                {
                    DrawLegend(mouseLegendIcons, selectedPage == MapNotebook.Page
                        ? new [] { "Tick or write", "Erase line", "Close map" }
                        : new [] { "Make note", "Erase note", "Close map" }, style);
                }
                else if (currentNote != null)
                {
                    // writing a note: the quill's stick moves it, the left one unless it was rebound
                    string quill = GameBindings.PadPath(GameActions.PadMap.QuillX) ?? "";
                    DrawPadKeyLegend(quill.Contains("rightStick") ? "RS" : "LS", "Move the note", style);
                }
                else
                {
                    DrawPadLegend(style);
                }
            }
            
            // each note's text measured where it is drawn, so that the whole of it selects the note
            noteRects.Clear();
            float noteMargin = 0.3f * style.fontSize;
            foreach (var note in mapPage.notes)
            {
                Vector2 size = style.CalcSize(new GUIContent(note.note));
                Rect text = new Rect(note.x * Screen.width / 320.0f, note.y * Screen.height / 200.0f - 10.0f,
                    Mathf.Max(size.x, 8.0f * Screen.width / 320.0f), size.y);
                noteRects[note] = new Rect(text.x - noteMargin, text.y - noteMargin, text.width + 2 * noteMargin, text.height + 2 * noteMargin);
            }

            foreach (var note in mapPage.notes)
            {
                if (note != currentNote)
                {
                    style.normal.textColor = note == highlightedNote ? highlightedTextColor : textColor;
                    GUI.Label(new Rect(note.x * Screen.width / 320.0f, note.y * Screen.height / 200.0f - 10.0f, 100, 20), note.note, style);
                }
            }
            
            if (selectedPage == MapNotebook.Page)
            {
                notebook.Draw(textColor, highlightedTextColor);
                notebook.ShowKeyboard(KeyboardNearQuill());
            }

            // Draw current note in highlight color while being edited
            if (currentNote != null)
            {
                style.normal.textColor = highlightedTextColor;
                GUI.Label(new Rect(currentNote.x * Screen.width / 320.0f, currentNote.y * Screen.height / 200.0f - 10.0f, 100, 20), currentNote.note, style);
            }

            if (currentNote != null)
            {
                // Show virtual keyboard if not already visible
                if (KeyboardGUI.sKeyboard != null && !KeyboardGUI.sKeyboard.IsVisible())
                {
                    KeyboardGUI.sKeyboard.Show(currentNote.note, (result) => {
                        if (result.Length == 0)
                        {
                            // Empty input cancels the note - keep existing note unchanged
                            currentNote = null;
                        }
                        else
                        {
                            currentNote.note = result;
                            currentNote = null;
                        }
                    }, () => {
                        // Cancel - restore note to initial value or delete if new
                        if (isNewNote)
                        {
                            // Delete new note
                            mapPage.notes.Remove(currentNote);
                        }
                        else
                        {
                            // Restore existing note to initial text, and to its place
                            currentNote.note = initialNoteText;
                            currentNote.x = initialNoteX;
                            currentNote.y = initialNoteY;
                        }
                        currentNote = null;
                    // isMapScreenKeyboard = true, allowCancel = true; a note as long as a line of the notebook (fix 651, the user's
                    // choice of 8 December 2026: the original's 46 characters were too short, and a note may run off the page)
                    }, KeyboardNearQuill(), "Note:", true, true, KeyboardGUI.LineMaxLength);
                }
                
                // Update note text continuously while keyboard is visible
                if (KeyboardGUI.sKeyboard != null && KeyboardGUI.sKeyboard.IsVisible())
                {
                    currentNote.note = KeyboardGUI.sKeyboard.CurrentText;
                }
                
                // Still allow physical keyboard input
                if (Event.current.isKey && Event.current.keyCode == KeyCode.Return && !Event.current.alt)
                {
                    if (KeyboardGUI.sKeyboard == null || !KeyboardGUI.sKeyboard.IsVisible())
                    {
                        if (currentNote.note.Length == 0)
                        {
                            mapPage.notes.Remove(currentNote);
                        }
                        currentNote = null;
                    }
                }
            }

#if false
            if (Gamepad.current?.xButton.isPressed ?? false)
            {
                for (int x = 0; x < 64; ++x)
                {
                    for (int y = 0; y < 64; ++y)
                    {
                        Tile t = LevelLoader.GetTile(x, y);
                        Tile p = LevelLoader.GetClosestTile(Camera.current.transform.position);
                        Vector2Int playerInt = new Vector2Int(p.x, p.y);
                        LevelLoader.GetLevel().pvs.CacheVisibilityFrom(playerInt);
                        if (LevelLoader.GetLevel().pvs.IsVisible(t) || (Gamepad.current?.bButton.isPressed ?? false))
                        {
                            GUI.Label(new Rect(xScale * (33 + 3 * x), Screen.height - yScale * (3 * y + 10), 20, 20), $"{t.type}");
                        }
                    }
                }
            }
#endif
#if false
            if (Gamepad.current?.bButton.isPressed ?? false)
            {
                for (int x = 0; x < 64; ++x)
                {
                    for (int y = 0; y < 64; ++y)
                    {
                        Tile t = LevelLoader.GetTile(x, y);
                        GUI.Label(new Rect(xScale * (33 + 3 * x), Screen.height - yScale * (3 * y + 10), 20, 20), $"{t.floorHeight}");
                    }
                }
            }
#endif
            GuiInput.TryConsumeClickInPanel(mapRect);
        }
    }
    
    public MapSaveData SaveToData()
    {
        MapSaveData saveData = new MapSaveData();
        saveData.notebookTodo = notebook.Todo;
        saveData.notebookDone = notebook.Done;
        
        // Save all map pages (starting from index 1, since 0 is unused)
        for (int i = 1; i < mapPages.Length; i++)
        {
            if (mapPages[i] != null)
            {
                MapPageSaveData pageData = new MapPageSaveData();
                
                // Only save mapped data for levels 1-8 (actual explorable levels)
                // Level 9 has no map, levels 10-20 are note-only pages
                if (i <= 8 && mapPages[i].mapped != null)
                {
                    pageData.mappedRLE = MapSaveData.EncodeMappedToRLE(mapPages[i].mapped);
                }
                
                // Always save notes for all levels
                if (mapPages[i].notes != null)
                {
                    foreach (MapNote note in mapPages[i].notes)
                    {
                        pageData.notes.Add(new MapNote
                        {
                            note = note.note,
                            x = note.x,
                            y = note.y
                        });
                    }
                }
                
                saveData.pages.Add(pageData);
            }
            else
            {
                saveData.pages.Add(null);
            }
        }
        
        return saveData;
    }
    
    public void LoadFromData(MapSaveData data)
    {
        if (data == null) return;

        notebook.Load(data.notebookTodo, data.notebookDone);

        if (data.pages == null) return;
        
        // Restore map pages (starting from index 1)
        for (int i = 1; i < mapPages.Length && i - 1 < data.pages.Count; i++)
        {
            if (data.pages[i - 1] != null && mapPages[i] != null)
            {
                MapPageSaveData pageData = data.pages[i - 1];
                
                // Restore mapped array from RLE (only for levels 1-8)
                if (!string.IsNullOrEmpty(pageData.mappedRLE) && mapPages[i].mapped != null)
                {
                    mapPages[i].mapped = MapSaveData.DecodeMappedFromRLE(pageData.mappedRLE, 64 * 64);
                    
                    // Only update tiles if the level is already loaded
                    // We don't want to load all levels just for map data - they'll be loaded when needed
                    if (LevelLoader.sLevelLoader.levels[i] != null)
                    {
                        // Save mapped array before resetting (notes will be restored from pageData after Init)
                        bool[] savedMapped = (bool[])mapPages[i].mapped.Clone();
                        
                        // Reset col and bg properly (includes CloneStamp operations to hide UI elements)
                        mapPages[i].Init();
                        
                        // Restore mapped array
                        mapPages[i].mapped = savedMapped;
                        
                        
                        // Redraw all revealed tiles (pass level index so DrawWall uses correct level's tiles)
                        for (int tileIdx = 0; tileIdx < mapPages[i].mapped.Length; tileIdx++)
                        {
                            if (mapPages[i].mapped[tileIdx])
                            {
                                int x = tileIdx % 64;
                                int y = tileIdx / 64;
                                Tile t = LevelLoader.sLevelLoader.levels[i].tiles[x, y];
                                if (t != null)
                                {
                                    mapPages[i].UpdateTile(t, i);
                                }
                            }
                        }
                        
                        // Apply the texture changes
                        mapPages[i].bg.SetPixels(mapPages[i].col);
                        mapPages[i].bg.Apply();
                    }
                    else
                    {
                        // The level is not loaded yet: the page is wiped of the game played before
                        // and drawn the first time the level is (MapPage.Update()).
                        mapPages[i].Clear();
                    }
                }
                
                // Restore notes from save data
                mapPages[i].notes.Clear();
                if (pageData.notes != null)
                {
                    foreach (MapNote savedNote in pageData.notes)
                    {
                        mapPages[i].notes.Add(new MapNote
                        {
                            note = savedNote.note,
                            x = savedNote.x,
                            y = savedNote.y
                        });
                    }
                }
            }
        }
    }
}
