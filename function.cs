// <mdk sortorder="99" />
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
using VRage.Game.ModAPI;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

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
            MyIni ini = getINI(block?.CustomData);
            if (ini == null) L.Error("at block '" + block.CustomName + "'");
            return ini;
        }
        static MyIni getINI(string data)
        {
            MyIni ini = new MyIni();
            MyIniParseResult parseResult;
            if (!ini.TryParse(data, out parseResult))
            {
                L.Error("Invalid data :'" + parseResult.ToString() + "'");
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
        * retrieves a single block with name or a list with group name
        * @param name the name of the block or group name
        * @return a list of blocks or null 
        */
        static List<IMyTerminalBlock> getBlockOrGroups(string name)
        {
            List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
            IMyTerminalBlock block = MyGTS.GetBlockWithName(name);
            if (block != null) blocks.Add(block);
            else blocks = getBlocks(name);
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

        // Aggiungere una variabile di classe per il dizionario
        private Dictionary<MyItemType, item> cargoMap = new Dictionary<MyItemType, item>();

        public void scanCargo()
        {
            cargoItems.Clear();
            cargoMap.Clear();

            List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
            MyGTS.GetBlocks(blocks);

            // Riutilizziamo la stessa lista per evitare allocazioni ripetute
            List<MyInventoryItem> inventoryItems = new List<MyInventoryItem>();

            foreach (var block in blocks)
            {
                int inventoryCount = block.InventoryCount;
                // controllo se ha inventario
                if (inventoryCount <= 0) continue;

                for (int i = 0; i < inventoryCount; i++)
                {
                    var inventory = block.GetInventory(i);
                    // controllo se ci sono oggetti nel inventario
                    if (inventory == null) continue;

                    inventoryItems.Clear();
                    inventory.GetItems(inventoryItems);

                    foreach (var invItem in inventoryItems)
                    {
                        // Filtro componenti
                        if (invItem.Type.TypeId != "MyObjectBuilder_Component") continue;
                        item existingItem = null;
                        //controllo se ci sono già presenti gli stessi oggetti
                        if (cargoMap.TryGetValue(invItem.Type, out existingItem))
                        {// aggiungo la quantità agli oggetti esistenti
                            existingItem.Amount += invItem.Amount;
                        }
                        else
                        {// aggiungo il nuovo oggetto
                            var newItem = new item(invItem.Type, invItem.Amount);
                            cargoMap.Add(invItem.Type, newItem);
                            cargoItems.Add(newItem);
                        }
                    }
                }
            }
        }
        /**
        * verifica se l'input sia contenuto tra parentesi graffe e restutuisce se negato
        * @param input stringa da controllare
        * @param output stringa contenente l'input senza le parentesi graffe
        * @return bool se l'input è negato
        */
        public static bool parseBraces(string input, out string output)
        {
            bool negated = input.StartsWith("n{");
            output = "";
            if ((input.StartsWith("{") || negated) && input.EndsWith("}"))
            {
                int s = negated ? 1 : 0;
                output = input.Substring(1 + s, input.Length - 2 - s);
            }
            return negated;
        }
        /**
        * parsing di una lista csv
        * @param data stringa da parsing
        * @param separator separatore di default ','
        * @return lista di stringhe
        */
        public static List<string> ParseCsvList(string data, char separator = ',')
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(data)) return result;

            string[] parts = data.Split(separator);
            foreach (string part in parts)
            {
                string trimmed = part.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed))
                {
                    result.Add(trimmed);
                }
            }
            return result;
        }
    }
}
