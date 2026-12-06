// <mdk sortorder="11" />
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
        //************************************filter argument ********************
        // con MyINI ha ancora senso questa classe?
        class filter
        {
            public bool debugMode = false;
            private List<String> name = new List<String>();
            private List<System.Text.RegularExpressions.Regex> rx = new List<System.Text.RegularExpressions.Regex>();
            private String text;
            public filter(String text)
            {
                this.text = text;
            }
            public void AddPrefab(String type, String name)
            {
                String rx = "";
                switch (type)
                {
                    case "square": rx = @"\[(\w+)\]"; break;
                    case "key": rx = @"\s(" + name + @")\s"; break;
                    case "command": rx = @"(" + name + ")( +(.+))*"; break;
                    case "commandInt": rx = @"(" + name + @")( +([-\d]+))*"; break;
                    case "commandFloat": rx = @"(" + name + @")( +([-\d\.]+))*"; break;
                }
                this.Add(name, rx);
            }
            public void Add(String name, String rx)
            {
                this.name.Add(name);
                this.rx.Add(new System.Text.RegularExpressions.Regex(rx,
                  System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            }
            public List<String> Match(String name)
            {
                bool f = false;
                List<String> result = new List<String>();
                int i;
                for (i = 0; i < this.name.Count && !f; i++)
                    f = this.name[i] == name;
                if (f)
                {
                    i--;
                    System.Text.RegularExpressions.MatchCollection matches = this.rx[i].Matches(this.text);
                    // Report on each match.
                    foreach (System.Text.RegularExpressions.Match match in matches)
                    {
                        System.Text.RegularExpressions.GroupCollection groups = match.Groups;
                        for (i = 0; i < groups.Count; i++)
                            if (groups[i].ToString() != "") result.Add(groups[i].ToString());
                    }

                }
                if (!f) L.Error(name + " not found in name list");
                if (result.Count == 0) L.Print(name + " not found in argument");
                return result;
            }
        }
    }
}