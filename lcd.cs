// <mdk sortorder="11" />
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.CodeDom;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using VRage;
using VRage.Collections;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

namespace IngameScript
{
    /**
     * Gestisce la scrittura di testo su LCD e sugli altri blocchi che espongono
     * superfici testuali. Il costruttore cerca nel nome dei blocchi la sottostringa
     * indicata (senza distinzione tra maiuscole e minuscole) e registra tutte le
     * superfici disponibili su ciascun blocco trovato.
     *
     * Configurazione
     * --------------
     * Il parametro customData del costruttore accetta una configurazione INI
     * predefinita, applicata a tutti i blocchi trovati. I Custom Data dei singoli
     * blocchi possono sovrascrivere ciascuna chiave separatamente:
     *
     * [LCD]
     * mode=mirror
     * columns=1
     * number=1
     * surface=1 ; indice zero-based, per selezionare la seconda superficie
     * scrolling=false
     * blink=true
     *
     * mode accetta:
     * - mirror: ogni schermo riceve l'intero testo (valore predefinito).
     * - split: il testo riempie gli schermi configurati in split in sequenza.
     *   gli schermi vengono riempiti in ordine usando `number` come riferimento
     * surface indica l'indice zero-based della superficie da usare in blocchi
     * multi schermo; se non specificato vengono usate tutte le superfici.
     *
     * -columns accetta 1 o 2 (valore predefinito 1). Con columns=2, il contenuto
     * assegnato a quella superficie viene diviso in due porzioni e mostrato in
     * colonne affiancate; le righe vengono adattate alla larghezza disponibile.
     * 
     * L'overflow passa al pannello split successivo secondo l'ordine indicato.
     * Se l'ultimo pannello ha scrolling=true, il testo che non entra scorre
     * verso l'alto e ricomincia dall'inizio quando il main chiama
     * Update(elapsedSeconds); se false, il testo oltre la capacita' complessiva
     * e' nascosto. scrolling accetta true o false (predefinito false).
     * blink accetta true o false (predefinito false); se true, antepone al testo
     * il carattere corrente della sequenza blinkchar.
     * 
     *
     * Scrittura
     * ---------
     * handler.Write("Pronto");       // aggiunge il contenuto e aggiorna gli LCD
     * handler.Write("\nIn attesa", true); // sostituisce al contenuto precedente
     * handler.Clear();               // svuota il contenuto
     * L'opzione
     * a due colonne usa sprite e imposta la superficie in modalita' SCRIPT; una
     * singola colonna usa WriteText e la modalita' TEXT_AND_IMAGE.
     * Per animare gli schermi scrolling, chiamare
     * handler.Update(Runtime.TimeSinceLastRun.TotalSeconds) dal main a ogni esecuzione.
     *
     * Custom Data INI non valido o valori mode/columns non supportati vengono
     * segnalati: un errore nella configurazione comune interrompe la costruzione,
     * mentre il blocco con configurazione non valida viene ignorato. I blocchi che
     * corrispondono alla ricerca ma non espongono superfici testuali vengono
     * segnalati; se non resta alcuna superficie utilizzabile viene segnalato anche
     * questo caso.
     */
    public partial class Program : MyGridProgram
    {
        public static string[] blinkchar = new string[] { "|", "/", "-", "\\", "|", "/", "-", "\\" };
        public static int blinkStep = 0;
        public const int blinkMultiplier=2;
        public class LCDHandler
        {
            private readonly List<LCDDisplay> displays = new List<LCDDisplay>();
            private readonly StringBuilder content = new StringBuilder();
            private double blinkElapsed;

            public LCDHandler(string name, string customData = null)
            {
                if (string.IsNullOrWhiteSpace(name))
                    throw new ArgumentException("A block-name search string is required.", "name");

                LCDSettings defaults = new LCDSettings();
                if (!string.IsNullOrWhiteSpace(customData))
                {
                    MyIni commonIni = new MyIni();
                    MyIniParseResult parseResult;
                    if (!commonIni.TryParse(customData, out parseResult))
                    {
                        string error = "Invalid common LCD configuration: " + parseResult.ToString();
                        ReportError(error);
                        throw new ArgumentException(error, "customData");
                    }

                    string configurationError;
                    if (!TryApplyConfiguration(commonIni, defaults, out configurationError))
                    {
                        ReportError("Invalid common LCD configuration: " + configurationError);
                        throw new ArgumentException(configurationError, "customData");
                    }
                }

                List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
                MyGTS.GetBlocksOfType(blocks, block =>
                    block.CustomName.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);

                int sequence = 0;
                for (int blockIndex = 0; blockIndex < blocks.Count; blockIndex++)
                {
                    IMyTerminalBlock block = blocks[blockIndex];
                    LCDSettings settings = defaults.Clone();
                    string blockData = block.CustomData;

                    if (!string.IsNullOrWhiteSpace(blockData)
                        && blockData.IndexOf("[LCD", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        MyIni blockIni = new MyIni();
                        MyIniParseResult parseResult;
                        if (!blockIni.TryParse(blockData, out parseResult))
                        {
                            ReportError("Invalid CustomData on '" + block.CustomName + "': " + parseResult.ToString());
                            continue;
                        }

                        string configurationError;
                        if (!TryApplyConfiguration(blockIni, settings, out configurationError))
                        {
                            ReportError("Invalid LCD configuration on '" + block.CustomName + "': " + configurationError);
                            continue;
                        }
                    }

                    IMyTextSurfaceProvider provider = block as IMyTextSurfaceProvider;
                    if (provider != null)
                    {
                        int surfaceCount = provider.SurfaceCount;
                        if (surfaceCount <= 0)
                        {
                            ReportError("Block '" + block.CustomName + "' does not provide any text surfaces.");
                            continue;
                        }

                        if (settings.Surface.HasValue
                            && (settings.Surface.Value < 0 || settings.Surface.Value >= surfaceCount))
                        {
                            ReportError("Invalid LCD surface index on '" + block.CustomName + "'.");
                            continue;
                        }

                        int firstSurface = settings.Surface.HasValue ? settings.Surface.Value : 0;
                        int endSurface = settings.Surface.HasValue ? firstSurface + 1 : surfaceCount;
                        for (int surfaceIndex = firstSurface; surfaceIndex < endSurface; surfaceIndex++)
                        {
                            IMyTextSurface surface = provider.GetSurface(surfaceIndex);
                            if (surface == null)
                            {
                                ReportError("Block '" + block.CustomName + "' returned a null text surface at index " + surfaceIndex + ".");
                                continue;
                            }

                            displays.Add(new LCDDisplay(surface, settings.Clone(), sequence++));
                        }
                    }
                    else
                    {
                        IMyTextSurface surface = block as IMyTextSurface;
                        if (surface == null)
                        {
                            ReportError("Block '" + block.CustomName + "' does not provide a text surface.");
                            continue;
                        }

                        if (settings.Surface.HasValue && settings.Surface.Value != 0)
                        {
                            ReportError("Invalid LCD surface index on '" + block.CustomName + "'.");
                            continue;
                        }

                        displays.Add(new LCDDisplay(surface, settings.Clone(), sequence++));
                    }
                }

                if (displays.Count == 0)
                    ReportError("No usable text surfaces matched '" + name + "'.");
            }

            public void Write(string text, bool replace = false)
            {
                if (replace)
                {
                    content.Clear();
                    ResetScrollPositions();
                }

                content.Append(text ?? string.Empty);
                Render();
            }

            public void Clear()
            {
                content.Clear();
                Render();
            }

            public bool RequiresUpdates
            {
                get
                {
                    for (int i = 0; i < displays.Count; i++)
                    {
                        if (displays[i].Settings.Scrolling || displays[i].Settings.Blink)
                            return true;
                    }

                    return false;
                }
            }

            public void Update(double elapsedSeconds)
            {
                if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || elapsedSeconds < 0)
                    throw new ArgumentException("Elapsed time must be a non-negative finite value.", "elapsedSeconds");

                if (elapsedSeconds == 0 || displays.Count == 0)
                    return;

                bool hasBlinkingDisplay = false;
                for (int i = 0; i < displays.Count; i++)
                {
                    if (displays[i].Settings.Blink)
                    {
                        hasBlinkingDisplay = true;
                        break;
                    }
                }

                if (hasBlinkingDisplay && blinkchar != null && blinkchar.Length > 0)
                {
                    blinkElapsed += elapsedSeconds * blinkMultiplier;
                    int steps = (int)Math.Floor(blinkElapsed);
                    if (steps > 0)
                    {
                        blinkElapsed -= steps;
                        blinkStep = (blinkStep + steps % blinkchar.Length) % blinkchar.Length;
                    }
                }

                for (int i = 0; i < displays.Count; i++)
                {
                    if (displays[i].Settings.Scrolling)
                        displays[i].ScrollPosition += elapsedSeconds * 2.0;
                }

                Render();
            }

            private void Render()
            {
                if (displays.Count == 0)
                    return;

                string[] sourceLines = NormalizeLines(content.ToString());
                List<LCDDisplay> splitDisplays = new List<LCDDisplay>();
                for (int i = 0; i < displays.Count; i++)
                {
                    LCDDisplay display = displays[i];
                    if (string.Equals(display.Settings.Mode, "split", StringComparison.OrdinalIgnoreCase))
                    {
                        splitDisplays.Add(display);
                    }
                    else
                    {
                        string[] mirrorLines = display.Settings.Blink
                            ? AddBlinkPrefix(sourceLines)
                            : sourceLines;
                        TextCursor mirrorCursor = new TextCursor();
                        List<string> lines = ReadLines(
                            mirrorLines,
                            mirrorCursor,
                            display,
                            int.MaxValue);
                        RenderLines(display, lines, display.Settings.Scrolling);
                    }
                }

                splitDisplays.Sort(delegate(LCDDisplay left, LCDDisplay right)
                {
                    int numberComparison = left.Settings.Number.CompareTo(right.Settings.Number);
                    return numberComparison != 0
                        ? numberComparison
                        : left.Sequence.CompareTo(right.Sequence);
                });

                TextCursor cursor = new TextCursor();
                for (int i = 0; i < splitDisplays.Count; i++)
                {
                    LCDDisplay display = splitDisplays[i];
                    int capacity = GetMetrics(display).Capacity;
                    bool lastDisplay = i == splitDisplays.Count - 1;
                    bool scroll = lastDisplay && display.Settings.Scrolling;
                    int linesToRead = scroll ? int.MaxValue : capacity;
                    bool hasBlinkPrefix = display.Settings.Blink;
                    if (hasBlinkPrefix && !scroll)
                        linesToRead--;

                    List<string> lines = ReadLines(sourceLines, cursor, display, linesToRead);
                    if (hasBlinkPrefix)
                        lines.Insert(0, GetBlinkCharacter());

                    RenderLines(display, lines, scroll);
                }
            }

            private void RenderLines(LCDDisplay display, List<string> lines, bool scrolling)
            {
                SurfaceMetrics metrics = GetMetrics(display);
                bool hasOverflow = lines.Count > metrics.Capacity;
                if (!scrolling)
                    display.ScrollPosition = 0;
                else if (hasOverflow)
                    display.ScrollPosition %= lines.Count;

                int offset = scrolling && hasOverflow
                    ? (int)Math.Floor(display.ScrollPosition)
                    : 0;
                List<string> visibleLines = new List<string>();
                for (int i = 0; i < metrics.Capacity; i++)
                {
                    int lineIndex = offset + i;
                    if (scrolling && hasOverflow)
                        lineIndex %= lines.Count;
                    if (lineIndex < lines.Count)
                        visibleLines.Add(lines[lineIndex]);
                }

                if (display.Settings.Columns == 1)
                {
                    display.Surface.ContentType = ContentType.TEXT_AND_IMAGE;
                    display.Surface.WriteText(string.Join("\n", visibleLines.ToArray()), false);
                    return;
                }

                display.Surface.ContentType = ContentType.SCRIPT;
                Vector2 textureSize = display.Surface.TextureSize;
                float padding = display.Surface.TextPadding / 100f;
                float startX = (textureSize.X - display.Surface.SurfaceSize.X) / 2f
                    + display.Surface.SurfaceSize.X * padding;
                float startY = (textureSize.Y - display.Surface.SurfaceSize.Y) / 2f
                    + display.Surface.SurfaceSize.Y * padding;
                float columnWidth = metrics.Width;
                float lineHeight = metrics.LineHeight;

                using (var frame = display.Surface.DrawFrame())
                {
                    for (int i = 0; i < visibleLines.Count; i++)
                    {
                        int column = i / metrics.Rows;
                        int row = i % metrics.Rows;
                        MySprite sprite = MySprite.CreateText(
                            visibleLines[i],
                            display.Surface.Font,
                            Color.White,
                            display.Surface.FontSize,
                            TextAlignment.LEFT);
                        sprite.Position = new Vector2(
                            startX + column * columnWidth,
                            startY + row * lineHeight);
                        frame.Add(sprite);
                    }
                }
            }

            private List<string> ReadLines(
                string[] sourceLines,
                TextCursor cursor,
                LCDDisplay display,
                int maxLines)
            {
                List<string> result = new List<string>();
                SurfaceMetrics metrics = GetMetrics(display);
                float lineWidth = metrics.Width;

                while (cursor.LineIndex < sourceLines.Length && result.Count < maxLines)
                {
                    string line = sourceLines[cursor.LineIndex];
                    if (line.Length == 0 || cursor.CharacterIndex >= line.Length)
                    {
                        result.Add(string.Empty);
                        cursor.LineIndex++;
                        cursor.CharacterIndex = 0;
                        continue;
                    }

                    int consumed;
                    string wrapped = WrapNextLine(
                        line,
                        cursor.CharacterIndex,
                        lineWidth,
                        display.Surface,
                        out consumed);
                    result.Add(wrapped);
                    cursor.CharacterIndex += consumed;
                    if (cursor.CharacterIndex >= line.Length)
                    {
                        cursor.LineIndex++;
                        cursor.CharacterIndex = 0;
                    }
                }

                return result;
            }

            private string WrapNextLine(
                string text,
                int start,
                float width,
                IMyTextSurface surface,
                out int consumed)
            {
                int fittingLength = GetFittingLength(text, start, width, surface);
                if (fittingLength <= 0)
                    fittingLength = 1;

                int end = start + fittingLength;
                if (end < text.Length)
                {
                    int breakAt = -1;
                    for (int i = end - 1; i > start; i--)
                    {
                        if (char.IsWhiteSpace(text[i]))
                        {
                            breakAt = i;
                            break;
                        }
                    }

                    if (breakAt > start)
                        end = breakAt;
                }

                string result = text.Substring(start, end - start).TrimEnd();
                int next = end;
                while (next < text.Length && char.IsWhiteSpace(text[next]))
                    next++;
                consumed = next - start;
                return result;
            }

            private int GetFittingLength(string text, int start, float width, IMyTextSurface surface)
            {
                int low = 0;
                int high = text.Length - start;
                while (low < high)
                {
                    int candidateLength = low + (high - low + 1) / 2;
                    StringBuilder candidate = new StringBuilder(text.Substring(start, candidateLength));
                    Vector2 measured = surface.MeasureStringInPixels(
                        candidate,
                        surface.Font,
                        surface.FontSize);
                    if (measured.X <= width)
                        low = candidateLength;
                    else
                        high = candidateLength - 1;
                }

                return low;
            }

            private SurfaceMetrics GetMetrics(LCDDisplay display)
            {
                IMyTextSurface surface = display.Surface;
                float padding = surface.TextPadding / 100f;
                float usableWidth = surface.SurfaceSize.X * (1f - 2f * padding);
                float usableHeight = surface.SurfaceSize.Y * (1f - 2f * padding);
                float width = display.Settings.Columns == 2 ? usableWidth / 2f : usableWidth;
                Vector2 measuredLine = surface.MeasureStringInPixels(
                    new StringBuilder("Ag"),
                    surface.Font,
                    surface.FontSize);
                float lineHeight = measuredLine.Y;
                if (width <= 0 || usableHeight <= 0 || lineHeight <= 0)
                    throw new InvalidOperationException("The LCD surface has no usable text area.");

                int rows = Math.Max(1, (int)Math.Floor(usableHeight / lineHeight));
                return new SurfaceMetrics(width, lineHeight, rows, rows * display.Settings.Columns);
            }

            private string[] NormalizeLines(string text)
            {
                return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            }

            private string[] AddBlinkPrefix(string[] lines)
            {
                string[] prefixed = new string[lines.Length + 1];
                prefixed[0] = GetBlinkCharacter();
                Array.Copy(lines, 0, prefixed, 1, lines.Length);
                return prefixed;
            }

            private string GetBlinkCharacter()
            {
                if (blinkchar == null || blinkchar.Length == 0)
                    throw new InvalidOperationException("The LCD blink character sequence is empty.");
                int index = ((blinkStep % blinkchar.Length) + blinkchar.Length) % blinkchar.Length;
                return blinkchar[index];
            }

            private void ResetScrollPositions()
            {
                for (int i = 0; i < displays.Count; i++)
                    displays[i].ScrollPosition = 0;
            }

            private static bool TryApplyConfiguration(
                MyIni ini,
                LCDSettings settings,
                out string error)
            {
                error = null;
                string value;

                if (ini.ContainsKey("LCD", "mode"))
                {
                    value = ini.Get("LCD", "mode").ToString().Trim();
                    if (!string.Equals(value, "mirror", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(value, "split", StringComparison.OrdinalIgnoreCase))
                    {
                        error = "mode must be 'mirror' or 'split'.";
                        return false;
                    }
                    settings.Mode = value;
                }

                if (ini.ContainsKey("LCD", "columns"))
                {
                    int columns;
                    value = ini.Get("LCD", "columns").ToString().Trim();
                    if (!int.TryParse(value, out columns) || (columns != 1 && columns != 2))
                    {
                        error = "columns must be 1 or 2.";
                        return false;
                    }
                    settings.Columns = columns;
                }

                if (ini.ContainsKey("LCD", "number"))
                {
                    int number;
                    value = ini.Get("LCD", "number").ToString().Trim();
                    if (!int.TryParse(value, out number))
                    {
                        error = "number must be an integer.";
                        return false;
                    }
                    settings.Number = number;
                }

                if (ini.ContainsKey("LCD", "surface"))
                {
                    int surface;
                    value = ini.Get("LCD", "surface").ToString().Trim();
                    if (!int.TryParse(value, out surface) || surface < 0)
                    {
                        error = "surface must be a non-negative zero-based index.";
                        return false;
                    }
                    settings.Surface = surface;
                }

                if (ini.ContainsKey("LCD", "scrolling"))
                {
                    bool scrolling;
                    value = ini.Get("LCD", "scrolling").ToString().Trim();
                    if (!bool.TryParse(value, out scrolling))
                    {
                        error = "scrolling must be true or false.";
                        return false;
                    }
                    settings.Scrolling = scrolling;
                }

                if (ini.ContainsKey("LCD", "blink"))
                {
                    bool blink;
                    value = ini.Get("LCD", "blink").ToString().Trim();
                    if (!bool.TryParse(value, out blink))
                    {
                        error = "blink must be true or false.";
                        return false;
                    }
                    settings.Blink = blink;
                }

                return true;
            }

            private static void ReportError(string message)
            {
                if (L != null)
                    L.Error(message);
                else if (mEcho != null)
                    mEcho(message);
                else
                    throw new InvalidOperationException(message);
            }

            private sealed class LCDSettings
            {
                public string Mode = "mirror";
                public int Columns = 1;
                public int Number = 1;
                public int? Surface;
                public bool Scrolling;
                public bool Blink;

                public LCDSettings Clone()
                {
                    return new LCDSettings
                    {
                        Mode = Mode,
                        Columns = Columns,
                        Number = Number,
                        Surface = Surface,
                        Scrolling = Scrolling,
                        Blink = Blink
                    };
                }
            }

            private sealed class LCDDisplay
            {
                public readonly IMyTextSurface Surface;
                public readonly LCDSettings Settings;
                public readonly int Sequence;
                public double ScrollPosition;

                public LCDDisplay(IMyTextSurface surface, LCDSettings settings, int sequence)
                {
                    Surface = surface;
                    Settings = settings;
                    Sequence = sequence;
                }
            }

            private sealed class TextCursor
            {
                public int LineIndex;
                public int CharacterIndex;
            }

            private sealed class SurfaceMetrics
            {
                public readonly float Width;
                public readonly float LineHeight;
                public readonly int Rows;
                public readonly int Capacity;

                public SurfaceMetrics(float width, float lineHeight, int rows, int capacity)
                {
                    Width = width;
                    LineHeight = lineHeight;
                    Rows = rows;
                    Capacity = capacity;
                }
            }
        }
    }
}