// <mdk sortorder="12" />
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
        class Piston
        {  //************************************************* Piston class**********************************
            private List<PistonHandler> obj = new List<PistonHandler>();
            static public bool debugMode = false;
            private float _v;
            public float v
            {
                get { return _v; }
                set
                {
                    _v = value;
                    for (int i = 0; i < this.obj.Count; i++)
                        this.obj[i].v = value;
                }
            }
            public float x
            {
                get
                {
                    float tx = 0;
                    foreach (PistonHandler v in this.obj)
                        tx += v.x;
                    return tx;
                }
            }
            public float MaxLimit = 0;
            public float MinLimit = 0;
            private String name;
            //public float tollerance = 0;
            public bool OneByTime = true;
            //                                                             ------------constructor----------------
            // mode -> single, multi
            public Piston(String name, float min = -1, float max = -1)
            {
                this.name = name;
                // search block with name
                IMyPistonBase temp = (IMyPistonBase)MyGTS.GetBlockWithName(name);
                List<IMyTerminalBlock> pistonList;
                if (temp == null)
                {
                    pistonList = getBlocks(name);
                    if ((pistonList == null) || (pistonList.Count == 0)) throw new System.InvalidOperationException("'" + name + "' not found");
                    foreach (IMyTerminalBlock pistonEl in pistonList)
                    {
                        if (!(pistonEl is IMyPistonBase)) throw new System.InvalidOperationException("'" + pistonEl.CustomName + "' is not a piston");
                    }
                }
                else
                {
                    if (temp is IMyPistonBase) pistonList = new List<IMyTerminalBlock>();
                    else throw new System.InvalidOperationException("'" + name + "' is not a piston");
                    pistonList.Add(temp);
                }
                // set max min
                // filter
                if (max < 0) max = (pistonList[0] as IMyPistonBase).HighestPosition * pistonList.Count;
                if (min < 0) min = (pistonList[0] as IMyPistonBase).LowestPosition;
                this.MaxLimit = max;
                this.MinLimit = min;
                foreach (IMyTerminalBlock pistonEl in pistonList)
                {
                    // set max for element piston
                    float M = max;
                    if (max > (pistonEl as IMyPistonBase).HighestPosition)
                    {
                        M = (pistonEl as IMyPistonBase).HighestPosition;
                        max -= (pistonEl as IMyPistonBase).HighestPosition;
                    }
                    PistonHandler p = new PistonHandler(pistonEl as IMyPistonBase, min, M);
                    //read custom data
                    // find parallel command
                    filter f = new filter(pistonEl.CustomData);
                    f.Add("parallel", @"(parallel)(?:\s)(.+)");
                    List<String> res = f.Match("parallel");
                    if (res.Count > 2)
                    {
                        if (res[2] != "")
                        {
                            L.Print("res[2] '" + res[2] + "'");
                            IMyPistonBase temp2 = (IMyPistonBase)MyGTS.GetBlockWithName(res[2]);
                            List<IMyTerminalBlock> parallelList;
                            if (temp2 == null) // search parallel group
                            {
                                parallelList = getBlocks(res[2]);
                            }
                            else
                            {
                                parallelList = new List<IMyTerminalBlock>();
                                parallelList.Add(temp2);
                            }
                            if (parallelList == null) L.Error(res[2] + " not found");
                            else foreach (IMyTerminalBlock parallel in parallelList)
                            {
                                p.PistonParallel.Add(new PistonHandler(parallel as IMyPistonBase, min, M));
                            }

                        }
                    }
                    if (p.v != 0) this.v = p.v;
                    this.obj.Add(p);
                }
                L.Print("'" + this.name + "' x='" + this.x + "'");
                L.Print("limit " + this.MinLimit + "->" + this.MaxLimit);
            }
            static void debug(String t)
            {
                if (Piston.debugMode)
                    mEcho(t);
            }
            public void extend()
            {
                if (this.v < 0) this.v = -this.v;
                this.on(this.v);
            }
            public void retract()
            {
                if (this.v > 0) this.v = -this.v;
                this.on(this.v);
            }
            //*********************************************************** on ( float velocity ) **************************************
            public void on(float v)
            {
                float V = v;
                int start = 0;
                int step = 1;
                bool b = true, forward = true;
                if (v < 0) // v negative, start from last to first
                {
                    start = this.obj.Count - 1;
                    step = -1;
                    forward = false;
                }
                for (int i = start; ((i < this.obj.Count) && (i >= 0)); i += step)
                {
                    if (forward) // forward cicle
                    {
                        if ((b || !this.OneByTime) && (this.obj[i].x < this.obj[i].max)) // find the first piston can move
                        {
                            b = false;// force other piston after the first can move to V=0
                            V = v;
                        }
                        else V = 0; // if OneByTime is false, every piston is moved
                    }
                    else
                    {
                        if ((b || !this.OneByTime) && (this.obj[i].x > this.obj[i].min))
                        {
                            b = false;
                            V = v;
                        }
                        else V = 0;
                    }
                    this.obj[i].on(V);//apply v for piston and parallel piston
                    for (int j = 0; j < this.obj[i].PistonParallel.Count; j++)
                        this.obj[i].PistonParallel[j].on(V);
                }
                L.Print("Piston " + this.name + " on at V " + v);
            }
            //*********************************************************overload of on()
            public void on()
            {
                this.on(this.v);
            }
            //********************************************************* off () ***************************************************
            public void off()
            {
                for (int i = 0; i < this.obj.Count; i++)
                {
                    this.obj[i].off();
                    for (int j = 0; j < this.obj[i].PistonParallel.Count; j++)
                        this.obj[i].PistonParallel[j].off();
                }
                L.Print("Piston " + this.name + " off");
            }
            //********************************************************* go ( position terget) ****************************************
            public bool go(float x)
            {
                L.Print("go at " + x + " position");
                bool b = true;
                for (int i = 0; i < this.obj.Count; i++)
                {
                    float t = 0;
                    if ((x <= this.obj[i].max) && (x >= 0))
                    {
                        t = x;
                    }
                    else
                    {
                        if (x < 0) t = 0;
                        else t = this.obj[i].max;
                    }
                    x -= this.obj[i].max;
                    b = b && this.obj[i].go(t);
                    for (int j = 0; j < this.obj[i].PistonParallel.Count; j++)
                    {
                        bool b2 = this.obj[i].PistonParallel[j].go(t);
                        b = b && b2;
                    }
                }
                //turn off is useless because is already turned off in piston handler
                return b;
            }
            public List<PistonHandler> getPistonObj()
            {
                return this.obj;
            }
        }
        //************************************************************************* PistonHandler**************************************************
        class PistonHandler
        {
            private IMyPistonBase obj;
            public bool reverse = false;
            public float x
            {
                get
                {
                    float temp = ((float)Math.Round(this.obj.CurrentPosition * 10) / 10);
                    if (this.reverse) temp = this.max - temp;
                    return temp;
                }
            }
            public float v = 0;
            public List<PistonHandler> PistonParallel = new List<PistonHandler>();
            public readonly float max;
            public readonly float min;
            public PistonHandler(IMyPistonBase p, float min = -1, float max = -1)
            {
                this.obj = p;
                this.reverse = p.CustomData.ToLower().Contains("rev");
                // filter max and min
                if (max < 0) max = p.HighestPosition;
                if (min < 0) min = p.LowestPosition;
                if (max > p.HighestPosition) max = p.HighestPosition;
                this.obj.MaxLimit = max;
                this.obj.MinLimit = min;
                this.min = min;
                this.max = max;
                if (this.reverse) v = -p.Velocity;
                else v = p.Velocity;
            }
            public void extend()
            {
                if (this.v < 0) this.v = -this.v;
                this.on(this.v);
            }
            public void retract()
            {
                if (this.v > 0) this.v = -this.v;
                this.on(this.v);
            }
            public void on()
            {
                this.on(this.obj.Velocity);
            }
            public void on(float v)
            {
                this.obj.Enabled = true;
                if (this.reverse) this.obj.Velocity = -v;
                else this.obj.Velocity = v;
                this.v = v;
            }
            public void off()
            {
                this.obj.Enabled = false;
            }
            public bool go(float x)
            {
                //filter input
                if (x < this.min) x = this.min;
                if (x > this.max) x = this.max;
                // is reverse Piston?
                if (this.reverse) x = this.max - x;
                if (x > this.x)
                {
                    this.obj.MaxLimit = x;
                    this.obj.MinLimit = this.min;
                    this.obj.Enabled = true;
                    this.obj.Velocity = Math.Abs(this.v);
                }
                if (x < this.x)
                {
                    this.obj.MinLimit = x;
                    this.obj.MaxLimit = this.max;
                    this.obj.Enabled = true;
                    this.obj.Velocity = -Math.Abs(this.v);
                }
                if (x == this.x) this.off();
                return (x == this.x);
            }
        }
    }
}