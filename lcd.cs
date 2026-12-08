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
     * verso l'alto quando il main chiama Update(elapsedSeconds); se false,
     * il testo oltre la capacita' complessiva e' nascosto. scrolling accetta
     * true o false (predefinito false).
     * blink accetta true o false (predefinito false); se true, antepone al testo
     * il carattere corrente della sequenza blinkchar.
     * 
     *
     * Scrittura
     * ---------
     * handler.Write("Pronto");       // aggiunge il contenuto e aggiorna gli LCD
     * handler.Write("\nIn attesa", true); // sostituisce al contenuto precedente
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
            private string content = "";

            /**
             * Inizializza il gestore e individua le superfici da aggiornare.
             * Esempio: new LCDHandler("[Status]", "[LCD]\nmode=mirror\ncolumns=1")
             *
             * @param search Sottostringa da cercare nei nomi dei blocchi.
             * @param customData Configurazione INI comune; i Custom Data dei blocchi
             *                   prevalgono sulle chiavi omonime.
             * @exception ArgumentException Se search e' vuoto o contiene solo spazi.
             * @exception FormatException Se customData non e' INI valido o contiene
             *                            valori LCD non supportati.
             * @exception InvalidOperationException Se MyGTS non e' inizializzato.
             */
            public LCDHandler(string search, string customData = "")
            {
                if (string.IsNullOrWhiteSpace(search))
                    throw new ArgumentException("LCD search text cannot be empty.", "search");
                if (MyGTS == null)
                    throw new InvalidOperationException("The grid terminal system is not initialized.");

                MyIni defaults = ParseCustomData(customData, "LCDHandler configuration");
                ReadSettings(defaults, null, "LCDHandler configuration");

                List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
                MyGTS.GetBlocksOfType(blocks, block =>
                    block.CustomName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);

                for (int blockIndex = 0; blockIndex < blocks.Count; blockIndex++)
                {
                    IMyTerminalBlock block = blocks[blockIndex];
                    try
                    {
                        MyIni blockIni = ParseCustomData(block.CustomData, block.CustomName);
                        LCDSettings settings = ReadSettings(defaults, blockIni, block.CustomName);
                        AddBlockDisplays(block, settings);
                    }
                    catch (FormatException error)
                    {
                        L.Error(error.Message);
                    }
                }

                this.displays.Sort(CompareDisplays);
                if (this.displays.Count == 0)
                    L.Error("No text surfaces found for LCD search '" + search + "'.");
            }

            /**
             * Scrive il testo su tutte le superfici registrate.
             *
             * In modalita' mirror ogni superficie configurata in mirror riceve tutto
             * il testo. In modalita' split, il testo prosegue tra le superfici in
             * ordine numerico e passa al pannello successivo quando esce dall'area visibile.
             *
             * @param text Testo da aggiungere o con cui sostituire il contenuto.
             * @param append Se true aggiunge text al buffer dell'istanza; se false
             *               sostituisce il buffer (valore predefinito).
             * @exception ArgumentNullException Se text e' null.
             */
            public void Write(string text, bool append = true)
            {
                if (text == null) throw new ArgumentNullException("text");
                string nextContent = append ? this.content + text : text;
                if (nextContent != this.content)
                {
                    for (int displayIndex = 0; displayIndex < this.displays.Count; displayIndex++)
                        this.displays[displayIndex].ScrollOffset = 0f;
                }
                this.content = nextContent;
                RenderMirroredDisplays();
                RenderSplitDisplays();
            }

            /**
             * Avanza e ridisegna le superfici con scrolling abilitato.
             * Il main deve passare il tempo trascorso dall'ultimo aggiornamento.
             */
            public void Update(double elapsedSeconds)
            {
                if (elapsedSeconds <= 0) return;

                LCDDisplay lastSplitDisplay = null;
                for (int displayIndex = 0; displayIndex < this.displays.Count; displayIndex++)
                {
                    LCDDisplay candidate = this.displays[displayIndex];
                    if (candidate.Settings.Mode == "split"
                        && (lastSplitDisplay == null
                            || CompareSplitDisplays(candidate, lastSplitDisplay) > 0))
                    {
                        lastSplitDisplay = candidate;
                    }
                }

                bool hasScrollingDisplays = false;
                for (int displayIndex = 0; displayIndex < this.displays.Count; displayIndex++)
                {
                    LCDDisplay display = this.displays[displayIndex];
                    if (!display.Settings.Scrolling) continue;
                    if (display.Settings.Mode == "split" && display != lastSplitDisplay) continue;

                    display.ScrollOffset += (float)elapsedSeconds * 30f;
                    hasScrollingDisplays = true;
                }

                if (!hasScrollingDisplays) return;
                RenderMirroredDisplays();
                RenderSplitDisplays();
            }

            private void AddBlockDisplays(IMyTerminalBlock block, LCDSettings settings)
            {
                IMyTextSurfaceProvider provider = block as IMyTextSurfaceProvider;
                if (provider != null)
                {
                    if (settings.HasSurface)
                    {
                        if (settings.SurfaceIndex >= provider.SurfaceCount)
                        {
                            throw new FormatException("Invalid LCD surface on '" + block.CustomName
                                + "': index " + settings.SurfaceIndex + " is outside the available surfaces.");
                        }
                        this.displays.Add(new LCDDisplay(
                            block,
                            provider.GetSurface(settings.SurfaceIndex),
                            settings.SurfaceIndex,
                            settings));
                    }
                    else
                    {
                        for (int surfaceIndex = 0; surfaceIndex < provider.SurfaceCount; surfaceIndex++)
                        {
                            this.displays.Add(new LCDDisplay(
                                block,
                                provider.GetSurface(surfaceIndex),
                                surfaceIndex,
                                settings));
                        }
                    }
                    return;
                }

                IMyTextSurface surface = block as IMyTextSurface;
                if (surface != null)
                {
                    if (settings.HasSurface && settings.SurfaceIndex != 0)
                    {
                        throw new FormatException("Invalid LCD surface on '" + block.CustomName
                            + "': a single-surface block only supports index 0.");
                    }
                    this.displays.Add(new LCDDisplay(block, surface, 0, settings));
                    return;
                }

                L.Error("Block '" + block.CustomName + "' does not provide a text surface.");
            }

            /**
             * Aggiorna solo le superfici configurate in mirror; quelle in split
             * vengono aggiornate separatamente da RenderSplitDisplays.
             */
            private void RenderMirroredDisplays()
            {
                for (int displayIndex = 0; displayIndex < this.displays.Count; displayIndex++)
                {
                    LCDDisplay display = this.displays[displayIndex];
                    if (display.Settings.Mode != "mirror") continue;

                    if (display.Settings.Columns == 1)
                        RenderDisplay(display, this.content, null);
                    else
                    {
                        List<string> columns = PartitionText(this.content, 2);
                        RenderDisplay(display, columns[0], columns[1]);
                    }
                }
            }

            private void RenderSplitDisplays()
            {
                List<LCDDisplay> splitDisplays = new List<LCDDisplay>();
                for (int displayIndex = 0; displayIndex < this.displays.Count; displayIndex++)
                {
                    if (this.displays[displayIndex].Settings.Mode == "split")
                        splitDisplays.Add(this.displays[displayIndex]);
                }
                if (splitDisplays.Count == 0) return;

                splitDisplays.Sort(CompareSplitDisplays);
                string remaining = this.content;
                for (int displayIndex = 0; displayIndex < splitDisplays.Count; displayIndex++)
                {
                    LCDDisplay display = splitDisplays[displayIndex];
                    bool isLastDisplay = displayIndex == splitDisplays.Count - 1;

                    if (display.Settings.Columns == 1)
                    {
                        if (isLastDisplay && display.Settings.Scrolling)
                        {
                            RenderDisplay(display, remaining, null);
                        }
                        else
                        {
                            int lineCapacity = GetVisibleLineCount(display.Surface);
                            int textCapacity = Math.Max(
                                0,
                                lineCapacity - (display.Settings.Blink ? 1 : 0));
                            string page;
                            remaining = TakeText(
                                display.Surface,
                                remaining,
                                GetColumnWidth(display.Surface, 1),
                                textCapacity,
                                out page);
                            RenderDisplay(display, page, null);
                        }
                    }
                    else
                    {
                        float columnWidth = GetColumnWidth(display.Surface, 2);
                        if (isLastDisplay && display.Settings.Scrolling)
                        {
                            List<string> columns = PartitionText(remaining, 2);
                            RenderDisplay(display, columns[0], columns[1]);
                        }
                        else
                        {
                            int lineCapacity = GetVisibleLineCount(display.Surface);
                            int leftCapacity = Math.Max(
                                0,
                                lineCapacity - (display.Settings.Blink ? 1 : 0));
                            string page;
                            remaining = TakeText(
                                display.Surface,
                                remaining,
                                columnWidth,
                                leftCapacity + lineCapacity,
                                out page);
                            List<string> lines = WrapText(display.Surface, page, columnWidth);
                            int leftLineCount = Math.Min(leftCapacity, lines.Count);
                            string left = string.Join("\n", lines.Take(leftLineCount).ToArray());
                            string right = string.Join("\n", lines.Skip(leftLineCount).ToArray());
                            RenderDisplay(display, left, right);
                        }
                    }
                }
            }

            private static int GetVisibleLineCount(IMyTextSurface surface)
            {
                float padding = surface.TextPadding / 100f;
                float usableHeight = surface.SurfaceSize.Y * (1f - 2f * padding);
                float lineHeight = surface.MeasureStringInPixels(
                    new StringBuilder("M"),
                    surface.Font,
                    surface.FontSize).Y * 1.15f;
                return Math.Max(1, (int)(usableHeight / lineHeight));
            }

            private static float GetColumnWidth(IMyTextSurface surface, int columnCount)
            {
                float padding = surface.TextPadding / 100f;
                float usableWidth = surface.SurfaceSize.X * (1f - 2f * padding);
                return usableWidth / columnCount;
            }

            private static string TakeText(
                IMyTextSurface surface,
                string text,
                float maxWidth,
                int maxLines,
                out string remaining)
            {
                string normalized = text.Replace("\r", "");
                if (normalized.Length == 0 || maxLines <= 0)
                {
                    remaining = normalized;
                    return "";
                }

                int lineCount = 0;
                StringBuilder currentLine = new StringBuilder();
                for (int charIndex = 0; charIndex < normalized.Length; charIndex++)
                {
                    char next = normalized[charIndex];
                    if (next == '\n')
                    {
                        lineCount++;
                        currentLine.Clear();
                        if (lineCount >= maxLines && charIndex + 1 < normalized.Length)
                        {
                            remaining = normalized.Substring(charIndex + 1);
                            return normalized.Substring(0, charIndex);
                        }
                        continue;
                    }

                    currentLine.Append(next);
                    if (currentLine.Length > 1
                        && surface.MeasureStringInPixels(
                            currentLine,
                            surface.Font,
                            surface.FontSize).X > maxWidth)
                    {
                        currentLine.Length--;
                        lineCount++;
                        if (lineCount >= maxLines)
                        {
                            remaining = normalized.Substring(charIndex);
                            return normalized.Substring(0, charIndex);
                        }
                        currentLine.Clear();
                        currentLine.Append(next);
                    }
                }

                remaining = "";
                return normalized;
            }

            private static void WriteText(IMyTextSurface surface, string text)
            {
                surface.ContentType = ContentType.TEXT_AND_IMAGE;
                surface.WriteText(text, false);
            }

            private static void RenderDisplay(LCDDisplay display, string left, string right)
            {
                if (display.Settings.Blink)
                {
                    int step = (int)blinkStep / blinkMultiplier;
                    left = blinkchar[step] + "\n" + left;
                    blinkStep = (blinkStep + 1) % (blinkchar.Length * blinkMultiplier);
                }
                if (!display.Settings.Scrolling)
                {
                    if (right == null)
                        WriteText(display.Surface, left);
                    else
                        RenderColumns(display.Surface, left, right);
                    return;
                }

                RenderScrolling(display, left, right);
            }

            private static void RenderColumns(IMyTextSurface surface, string left, string right)
            {
                surface.ContentType = ContentType.SCRIPT;
                Vector2 textureSize = surface.TextureSize;
                Vector2 surfaceSize = surface.SurfaceSize;
                float padding = surface.TextPadding / 100f;
                float usableWidth = surfaceSize.X * (1f - 2f * padding);
                float columnWidth = usableWidth / 2f;
                float leftX = -textureSize.X / 2f
                    + (textureSize.X - surfaceSize.X) / 2f
                    + surfaceSize.X * padding;
                float rightX = leftX + columnWidth;

                List<string> leftLines = WrapText(surface, left, columnWidth);
                List<string> rightLines = WrapText(surface, right, columnWidth);
                int lineCount = Math.Max(leftLines.Count, rightLines.Count);
                float lineHeight = surface.MeasureStringInPixels(
                    new StringBuilder("M"),
                    surface.Font,
                    surface.FontSize).Y * 1.15f;
                float topY = -textureSize.Y / 2f
                    + (textureSize.Y - surfaceSize.Y) / 2f
                    + surfaceSize.Y * padding;

                using (MySpriteDrawFrame frame = surface.DrawFrame())
                {
                    for (int lineIndex = 0; lineIndex < lineCount; lineIndex++)
                    {
                        float y = topY + lineIndex * lineHeight;
                        if (lineIndex < leftLines.Count)
                            AddTextSprite(frame, surface, leftLines[lineIndex], leftX, y);
                        if (lineIndex < rightLines.Count)
                            AddTextSprite(frame, surface, rightLines[lineIndex], rightX, y);
                    }
                }
            }

            private static void RenderScrolling(LCDDisplay display, string left, string right)
            {
                IMyTextSurface surface = display.Surface;
                surface.ContentType = ContentType.SCRIPT;

                Vector2 textureSize = surface.TextureSize;
                Vector2 surfaceSize = surface.SurfaceSize;
                float padding = surface.TextPadding / 100f;
                bool hasRightColumn = right != null;
                float columnCount = hasRightColumn ? 2f : 1f;
                float usableWidth = surfaceSize.X * (1f - 2f * padding);
                float columnWidth = usableWidth / columnCount;
                float leftX = -textureSize.X / 2f
                    + (textureSize.X - surfaceSize.X) / 2f
                    + surfaceSize.X * padding;
                float rightX = leftX + columnWidth;
                List<string> leftLines = WrapText(surface, left, columnWidth);
                List<string> rightLines = hasRightColumn
                    ? WrapText(surface, right, columnWidth)
                    : new List<string>();
                int lineCount = Math.Max(leftLines.Count, rightLines.Count);
                float lineHeight = surface.MeasureStringInPixels(
                    new StringBuilder("M"),
                    surface.Font,
                    surface.FontSize).Y * 1.15f;
                float topY = -textureSize.Y / 2f
                    + (textureSize.Y - surfaceSize.Y) / 2f
                    + surfaceSize.Y * padding;
                float usableHeight = surfaceSize.Y * (1f - 2f * padding);
                int visibleLineCount = Math.Max(1, (int)(usableHeight / lineHeight));
                bool shouldScroll = lineCount > visibleLineCount;
                float cycleHeight = (lineCount + 1) * lineHeight;
                float offset = shouldScroll && cycleHeight > 0
                    ? display.ScrollOffset % cycleHeight
                    : 0f;

                using (MySpriteDrawFrame frame = surface.DrawFrame())
                {
                    for (int lineIndex = 0; lineIndex < lineCount; lineIndex++)
                    {
                        float y = topY + lineIndex * lineHeight - offset;
                        if (lineIndex < leftLines.Count)
                        {
                            AddTextSprite(frame, surface, leftLines[lineIndex], leftX, y);
                            if (shouldScroll)
                                AddTextSprite(frame, surface, leftLines[lineIndex], leftX, y + cycleHeight);
                        }
                        if (lineIndex < rightLines.Count)
                        {
                            AddTextSprite(frame, surface, rightLines[lineIndex], rightX, y);
                            if (shouldScroll)
                                AddTextSprite(frame, surface, rightLines[lineIndex], rightX, y + cycleHeight);
                        }
                    }
                }
            }

            private static void AddTextSprite(
                MySpriteDrawFrame frame,
                IMyTextSurface surface,
                string text,
                float x,
                float y)
            {
                MySprite sprite = MySprite.CreateText(
                    text,
                    surface.Font,
                    surface.FontColor,
                    surface.FontSize,
                    TextAlignment.LEFT);
                sprite.Position = new Vector2(x, y);
                frame.Add(sprite);
            }

            private static List<string> WrapText(
                IMyTextSurface surface,
                string text,
                float maxWidth)
            {
                List<string> result = new List<string>();
                string[] sourceLines = text.Replace("\r", "").Split('\n');
                for (int lineIndex = 0; lineIndex < sourceLines.Length; lineIndex++)
                {
                    string line = sourceLines[lineIndex];
                    if (line.Length == 0)
                    {
                        result.Add("");
                        continue;
                    }

                    StringBuilder current = new StringBuilder();
                    for (int charIndex = 0; charIndex < line.Length; charIndex++)
                    {
                        char next = line[charIndex];
                        current.Append(next);
                        if (current.Length > 1
                            && surface.MeasureStringInPixels(
                                current,
                                surface.Font,
                                surface.FontSize).X > maxWidth)
                        {
                            current.Length--;
                            result.Add(current.ToString());
                            current.Length = 0;
                            current.Append(next);
                        }
                    }
                    result.Add(current.ToString());
                }
                return result;
            }

            private static List<string> PartitionText(string text, int partCount)
            {
                // Divide il testo in porzioni contigue di lunghezza simile e, quando
                // possibile, sposta il confine a uno spazio senza perdere caratteri.
                List<string> parts = new List<string>();
                int start = 0;
                for (int partIndex = 1; partIndex < partCount; partIndex++)
                {
                    int target = text.Length * partIndex / partCount;
                    int maxBoundary = text.Length - (partCount - partIndex);
                    int boundary = Math.Max(start, Math.Min(target, maxBoundary));
                    int searchLimit = Math.Min(
                        maxBoundary,
                        target + Math.Max(1, text.Length / partCount / 3));
                    for (int index = boundary; index < searchLimit; index++)
                    {
                        if (char.IsWhiteSpace(text[index]))
                        {
                            boundary = index + 1;
                            break;
                        }
                    }
                    parts.Add(text.Substring(start, boundary - start));
                    start = boundary;
                }
                parts.Add(text.Substring(start));
                return parts;
            }

            private static int CompareDisplays(LCDDisplay left, LCDDisplay right)
            {
                // Ordinamento deterministico: posizione sulla griglia, nome e indice
                // della superficie per distinguere pannelli nella stessa posizione.
                int comparison = left.Block.Position.X.CompareTo(right.Block.Position.X);
                if (comparison != 0) return comparison;
                comparison = left.Block.Position.Y.CompareTo(right.Block.Position.Y);
                if (comparison != 0) return comparison;
                comparison = left.Block.Position.Z.CompareTo(right.Block.Position.Z);
                if (comparison != 0) return comparison;
                comparison = string.Compare(
                    left.Block.CustomName,
                    right.Block.CustomName,
                    StringComparison.OrdinalIgnoreCase);
                return comparison != 0
                    ? comparison
                    : left.SurfaceIndex.CompareTo(right.SurfaceIndex);
            }

            private static int CompareSplitDisplays(LCDDisplay left, LCDDisplay right)
            {
                if (left.Settings.HasNumber && right.Settings.HasNumber)
                {
                    int comparison = left.Settings.Number.CompareTo(right.Settings.Number);
                    if (comparison != 0) return comparison;
                }
                else if (left.Settings.HasNumber != right.Settings.HasNumber)
                {
                    return left.Settings.HasNumber ? -1 : 1;
                }

                return CompareDisplays(left, right);
            }

            private static MyIni ParseCustomData(string customData, string source)
            {
                if (string.IsNullOrWhiteSpace(customData)) return null;

                MyIni ini = new MyIni();
                MyIniParseResult parseResult;
                if (!ini.TryParse(customData, out parseResult))
                    throw new FormatException("Invalid LCD Custom Data on '" + source
                        + "': " + parseResult.ToString());
                return ini;
            }

            private static LCDSettings ReadSettings(MyIni defaults, MyIni overrides, string source)
            {
                LCDSettings settings = new LCDSettings();
                string mode = GetSetting(defaults, overrides, "mode");
                if (!string.IsNullOrEmpty(mode))
                {
                    mode = mode.Trim().ToLowerInvariant();
                    if (mode != "mirror" && mode != "split")
                        throw new FormatException("Invalid LCD mode on '" + source
                            + "': expected 'mirror' or 'split'.");
                    settings.Mode = mode;
                }

                string columns = GetSetting(defaults, overrides, "columns");
                if (!string.IsNullOrEmpty(columns))
                {
                    int columnCount;
                    if (!int.TryParse(columns.Trim(), out columnCount)
                        || (columnCount != 1 && columnCount != 2))
                    {
                        throw new FormatException("Invalid LCD columns on '" + source
                            + "': expected 1 or 2.");
                    }
                    settings.Columns = columnCount;
                }

                string surface = GetSetting(defaults, overrides, "surface");
                if (!string.IsNullOrEmpty(surface))
                {
                    int surfaceIndex;
                    if (!int.TryParse(surface.Trim(), out surfaceIndex) || surfaceIndex < 0)
                    {
                        throw new FormatException("Invalid LCD surface on '" + source
                            + "': expected a non-negative, zero-based index.");
                    }
                    settings.SurfaceIndex = surfaceIndex;
                    settings.HasSurface = true;
                }

                string number = GetSetting(defaults, overrides, "number");
                if (!string.IsNullOrEmpty(number))
                {
                    int displayNumber;
                    if (!int.TryParse(number.Trim(), out displayNumber))
                        throw new FormatException("Invalid LCD number on '" + source
                            + "': expected an integer.");
                    settings.Number = displayNumber;
                    settings.HasNumber = true;
                }

                string scrolling = GetSetting(defaults, overrides, "scrolling");
                if (!string.IsNullOrEmpty(scrolling))
                {
                    bool enabled;
                    if (!bool.TryParse(scrolling.Trim(), out enabled))
                        throw new FormatException("Invalid LCD scrolling on '" + source
                            + "': expected 'true' or 'false'.");
                    settings.Scrolling = enabled;
                }
                string blink = GetSetting(defaults, overrides, "blink");
                if (!string.IsNullOrEmpty(blink))
                {
                    bool enabled;
                    if (!bool.TryParse(blink.Trim(), out enabled))
                        throw new FormatException("Invalid LCD blink on '" + source
                            + "': expected 'true' or 'false'.");
                    settings.Blink = enabled;
                }
                return settings;
            }

            private static string GetSetting(MyIni defaults, MyIni overrides, string key)
            {
                if (overrides != null && overrides.ContainsKey("LCD", key))
                    return overrides.Get("LCD", key).ToString();
                if (defaults != null && defaults.ContainsKey("LCD", key))
                    return defaults.Get("LCD", key).ToString();
                return "";
            }

            private class LCDSettings
            {
                public string Mode = "mirror";
                public int Columns = 1;
                public int SurfaceIndex;
                public bool HasSurface;
                public int Number;
                public bool HasNumber;
                public bool Scrolling = false;
                public bool Blink = false;
            }

            private class LCDDisplay
            {
                public readonly IMyTerminalBlock Block;
                public readonly IMyTextSurface Surface;
                public readonly int SurfaceIndex;
                public readonly LCDSettings Settings;
                public float ScrollOffset;

                public LCDDisplay(
                    IMyTerminalBlock block,
                    IMyTextSurface surface,
                    int surfaceIndex,
                    LCDSettings settings)
                {
                    this.Block = block;
                    this.Surface = surface;
                    this.SurfaceIndex = surfaceIndex;
                    this.Settings = settings;
                }
            }
        }
    }
}