// <mdk sortorder="99" />
using Sandbox.ModAPI.Ingame;
using System.Collections.Generic;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    public partial class Program
    {
        /*
         * MyIni: parser del contenuto CustomData di un blocco terminale.
         *
         * Sintassi base:
         * [Sezione]
         * chiave=valore
         *
         * Le chiavi sono lette con ini.Get(sezione, chiave). Il valore restituito puo
         * essere convertito con metodi come ToString(), ToBoolean(false),
         * ToInt32(default), ToInt64(default), ToSingle(default) e ToDouble(default).
         * Specificare sempre un valore predefinito per evitare comportamenti imprevisti
         * quando la chiave o il valore non sono presenti.
         *
         * Usare TryParse(CustomData, out parseResult) prima di accedere ai dati:
         * un CustomData vuoto o non valido viene rifiutato. getINI(...) incapsula
         * parsing, segnalazione dell'errore e restituzione di null in caso di errore.
         *
         * Le sezioni e le chiavi sono accessibili senza distinguere maiuscole/minuscole;
         * GetSections() restituisce le sezioni presenti e ContainsSection()/ContainsKey()
         * consentono verifiche esplicite prima della lettura.
         *
         * Esempio:
         * [Piston]
         * reverse=true
         * parallel=Pistone sincronizzato
         *
         * bool reverse = ini.Get("Piston", "reverse").ToBoolean(false);
         * string parallel = ini.Get("Piston", "parallel").ToString().Trim();
         */
        /**
            * Retrieves the MyIni object from the CustomData of a terminal block.
            * @param block The terminal block to retrieve the MyIni object from.
            * @return The MyIni object parsed from the CustomData, or null if parsing fails.
            */
        static MyIni getINI(IMyTerminalBlock block)
        {
            MyIni ini = new MyIni();
            MyIniParseResult parseResult;
            if (!ini.TryParse(block.CustomData, out parseResult))
            {
                L.Error("Invalid CustomData on '" + block.CustomName + "': " + parseResult.ToString());
                return null;
            }
            return ini;
        }

        /**
            * Retrieves a list of terminal blocks that belong to a specified block group.
            * @param name The name of the block group to retrieve blocks from.
            * @return A list of terminal blocks in the specified group, or null if the group is not found.
            */
        static List<IMyTerminalBlock> getBlocks(string name)
        {
            IMyBlockGroup group = MyGTS.GetBlockGroupWithName(name);
            if (group == null)
            {
                L.Error("group '" + name + "' not found!");
                return null;
            }

            List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
            group.GetBlocks(blocks);
            return blocks;
        }
        /**
            * Retrieves a list of terminal blocks that belong to a specified grid.
            * @param gridId The entity ID of the grid to retrieve blocks from.
            * @return A list of terminal blocks in the specified grid.
            */
        static List<IMyTerminalBlock> getGridTerminalBlocks(long gridId)
        {
            List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
            if (gridId != 0) MyGTS.GetBlocksOfType(blocks, block => block.CubeGrid.EntityId == gridId);
            return blocks;
        }
    }
}
