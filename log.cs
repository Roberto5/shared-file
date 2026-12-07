// <mdk sortorder="100" />
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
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
    public partial class Program : MyGridProgram
    {
        //********************************************************* LOG  ********************************************
        
        class Log
        {
            private List<LogItem> message = new List<LogItem>();
            private List<LogDisplay> LCDs = new List<LogDisplay>();
            static public bool Echo = false;
            static public bool mode = true;
            static public bool completeLog = false;
            static public bool blink = false;
            private readonly string[] bs = new string[] { "|", "/", "-","\\", "|","/", "-","\\"};
            private int blinkIndex = 0;
            public Log(IEnumerable<IMyTerminalBlock> blocks = null)
            {
                if (blocks == null) return;

                foreach (IMyTerminalBlock block in blocks)
                {
                    if (block == null) continue;

                    MyIni ini = GetLogIni(block);
                    IMyTextSurfaceProvider provider = block as IMyTextSurfaceProvider;
                    if (provider != null)
                    {
                        int surfaceCount = provider.SurfaceCount;
                        bool hasIndexedConfiguration = surfaceCount > 1
                            && HasIndexedLogSections(ini, surfaceCount, block.CustomName);

                        for (int surfaceIndex = 0; surfaceIndex < surfaceCount; surfaceIndex++)
                        {
                            string section = "Log." + surfaceIndex;
                            string displayName = GetDisplayName(ini, section);
                            bool enabled = surfaceCount <= 1
                                || (hasIndexedConfiguration
                                    ? !string.IsNullOrEmpty(displayName)
                                    : surfaceIndex == 0);
                            if (string.IsNullOrEmpty(displayName)
                                && (surfaceCount <= 1
                                    || (!hasIndexedConfiguration && surfaceIndex == 0)))
                            {
                                displayName = GetDisplayName(ini, "Log");
                            }

                            this.LCDs.Add(new LogDisplay(provider.GetSurface(surfaceIndex), displayName, enabled));
                        }
                    }
                    else
                    {
                        IMyTextSurface surface = block as IMyTextSurface;
                        if (surface != null)
                        {
                            string displayName = GetDisplayName(ini, "Log.0");
                            if (string.IsNullOrEmpty(displayName))
                                displayName = GetDisplayName(ini, "Log");
                            this.LCDs.Add(new LogDisplay(surface, displayName, true));
                        }
                        else
                        {
                            this.Error("Block '" + block.CustomName + "' does not provide a text surface.");
                        }
                    }
                }
            }
            public void clear()
            {
                this.message.Clear();
            }
            public void Print()
            {
                string prefix = "";
                if (Log.blink)
                {
                    prefix = bs[blinkIndex] + "\n";
                    blinkIndex = (blinkIndex + 1) % bs.Length;
                }

                string completeText = prefix + GetMessageText(null);
                foreach (LogDisplay display in this.LCDs)
                    display.Surface.WriteText(display.Enabled
                        ? prefix + GetMessageText(display.Name)
                        : "");
                if (Log.Echo) mEcho(completeText);

            }
            public void Print(String text, String display = "Debug")
            {
                int i;
                if (Log.mode || (display == "Error"))
                {
                    i = this.message.FindIndex(x => x.name == display);
                    if (i > -1) this.message[i].Add(text);
                    else this.message.Add(new LogItem(display, text));
                }
            }
            public void Error(String text)
            {
                this.Print(text, "Error");
            }

            private MyIni GetLogIni(IMyTerminalBlock block)
            {
                string customData = block.CustomData;
                if (string.IsNullOrWhiteSpace(customData)
                    || customData.IndexOf("[Log", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return null;
                }

                MyIni ini = new MyIni();
                MyIniParseResult parseResult;
                if (!ini.TryParse(customData, out parseResult))
                {
                    this.Error("Invalid CustomData on '" + block.CustomName + "': " + parseResult.ToString());
                    return null;
                }

                return ini;
            }

            private bool HasIndexedLogSections(MyIni ini, int surfaceCount, string blockName)
            {
                if (ini == null) return false;

                List<string> sections = new List<string>();
                ini.GetSections(sections);
                bool found = false;
                foreach (string section in sections)
                {
                    if (!section.StartsWith("Log.", StringComparison.OrdinalIgnoreCase)) continue;

                    found = true;
                    int surfaceIndex;
                    string indexText = section.Substring("Log.".Length);
                    if (!int.TryParse(indexText, out surfaceIndex)
                        || surfaceIndex < 0
                        || surfaceIndex >= surfaceCount)
                    {
                        this.Error("Invalid log surface section [" + section + "] on '" + blockName + "'.");
                    }
                }

                return found;
            }

            private string GetDisplayName(MyIni ini, string section)
            {
                if (ini == null) return null;

                string displayName = ini.Get(section, "display").ToString().Trim();
                return string.IsNullOrEmpty(displayName) ? null : displayName;
            }

            private string GetMessageText(string displayName)
            {
                StringBuilder text = new StringBuilder();
                foreach (LogItem item in this.message)
                {
                    if (displayName == null
                        || string.Equals(item.name, displayName, StringComparison.OrdinalIgnoreCase))
                    {
                        text.Append(Log.completeLog ? item.getCompleteLog() : item.ToString()).Append("\n");
                    }
                }
                return text.ToString();
            }

            private class LogDisplay
            {
                public IMyTextSurface Surface;
                public string Name;
                public bool Enabled;

                public LogDisplay(IMyTextSurface surface, string name, bool enabled)
                {
                    this.Surface = surface;
                    this.Name = name;
                    this.Enabled = enabled;
                }
            }
        }
        class LogItem
        {
            public String name;
            public List<String> message = new List<string>();
            private static int _dim = 10;
            // Limit the number of stored messages; if overflow is true, remove the oldest message when a new one is added
            public bool overflow = true;
            public LogItem(string name, String message)
            {
                this.name = name;
                this.message.Add(message);
            }
            public void Add(String message)
            {
                // Remove the oldest message if the limit is exceeded
                if ((this.message.Count >= LogItem.dim) && this.overflow) this.message.RemoveAt(0); 
                this.message.Add(message);
            }
            /**
                * Return a string representation of the log item, including its name and the last logItem.dim messages.
                * @return A string representation of the log item.
                */
            public override String ToString()
            {
                List<string> item;
                if (this.message.Count > LogItem.dim) item = this.message.GetRange(this.message.Count - LogItem.dim , LogItem.dim);
                else item = this.message;
                return this.name + ":\n" + String.Join("\n", item.ToArray()) + "\n";
            }
            public string getCompleteLog()
            {
                return this.name + ":\n" + String.Join("\n", this.message.ToArray()) + "\n";
            }

            public static int dim
            {
                get { return _dim; }
                set { _dim = Math.Max(1, value); }
            }
        }
    }
}