// <mdk sortorder="0" />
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
    /**
        gestione dei LCD
        il costruttore prende in in gresso una sctringa e cerca i blocchi che contengono quella stringa
        estrae i parametri di configurazione dai custom data in formato INI
        il costruttore può anche usare custom data passati come parametro applicandoli a tutti i blocchi lcd
        i custom data dei singoli blocchi hanno priorità rispetto alla stringa passata dal costruttore

        impostare i paramentri per definire se gli schermi devono copiare lo stesso testo 
        uguale su tutti o dividere il testo a seconda di come sono posizionati gli schermi.

        imposare paramentri per dividere uno schermo in 2 colonne.
    
        
    
    */
    public partial class Program : MyGridProgram
    {
        public class LCDHandler
        {
            public LCDHandler(string search, string customData="")
            {
                
            }
        }
    }
}