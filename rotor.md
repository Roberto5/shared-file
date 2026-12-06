# Classe `Rotor`

`Rotor` è un wrapper per comandare uno o più rotori di *Space Engineers* come
un unico attuatore. Permette di impostare la velocità, arrestare i rotori e
richiedere loro di raggiungere un angolo. La classe è annidata in `Program` ed
è pensata per essere usata in uno script Programmable Block; dipende da
`MyGTS`, `getBlocks`, `L` e `MyIni`.

## Creazione

```csharp
Rotor antenna = new Rotor("Antenna", min: -90, max: 90);
```

Il parametro `name` viene cercato prima come nome di un singolo blocco; se non
viene trovato, viene usato come nome di un gruppo. Il gruppo deve contenere
rotori.

| Parametro | Significato |
| --- | --- |
| `name` | Nome esatto di un rotore oppure di un gruppo di rotori. |
| `min` | Limite angolare inferiore, in gradi. Il valore predefinito `-361` indica nessun limite inferiore configurato. |
| `max` | Limite angolare superiore, in gradi. Il valore predefinito `361` indica nessun limite superiore configurato. |

Durante la creazione, i limiti vengono assegnati ai rotori. Con `reverse=true`,
i limiti vengono invertiti e negati quando sono applicati al blocco. Se il
nome non individua un blocco né un gruppo valido, il costruttore può generare
`InvalidOperationException`.

## Custom Data

I Custom Data di ciascun rotore usano il formato INI seguente:

```ini
[Rotor]
reverse=false
shift=0
main=false
```

Tutte le chiavi sono facoltative:

| Chiave | Tipo | Descrizione |
| --- | --- | --- |
| `reverse` | Booleano | Inverte il verso logico del rotore e il segno della velocità fisica. Predefinito: `false`. |
| `shift` | Intero | Correzione angolare in gradi, applicata alla lettura e al target. Predefinito: `0`. |
| `main` | Booleano | Se `true`, seleziona questo rotore come principale del gruppo; la proprietà `a` legge l'angolo da questo rotore. Ha effetto solo quando `name` identifica un gruppo. |

Se più rotori del gruppo hanno `main=true`, viene scelto l'ultimo nell'ordine
restituito dal gruppo. Se nessuno è marcato, viene usato il primo. Il Custom
Data deve essere INI valido; in caso contrario viene scritto un errore nel log
e le impostazioni di quel blocco vengono ignorate. Un valore `shift` non
numerico viene segnalato nel log e lascia lo shift a zero. Il precedente formato
testuale libero non viene più interpretato.

## Proprietà

| Proprietà | Descrizione |
| --- | --- |
| `a` | Angolo logico, in gradi, del rotore principale, normalizzato nell'intervallo `0`–`359`. Tiene conto di `reverse` e `shift`. |
| `v` | Velocità logica firmata in RPM. Assegnarla aggiorna la velocità memorizzata da tutti gli handler, ma non avvia da sola i rotori. |
| `debugMode` | Campo statico disponibile per la modalità debug. |

## Metodi

### `on(float velocity)` e `on()`

Abilitano tutti i rotori e impostano la velocità. Il segno indica la direzione;
`reverse=true` inverte il segno usato sul blocco. `on()` riutilizza il valore
corrente di `v`. La velocità viene espressa in RPM.

### `off()`

Disabilita tutti i rotori. Non azzera la velocità memorizzata in `v`.

### `go(int angle)`

Richiede a tutti i rotori di raggiungere `angle`, espresso in gradi. Il target
viene corretto per `reverse` e `shift` e normalizzato in un giro completo. Il
metodo sceglie la direzione in base al percorso angolare più breve, tenendo
conto dei limiti configurati.

`go()` non attende il completamento: chiamarlo periodicamente, per esempio da
`Main`, finché restituisce `true`. Il risultato è `true` solo quando tutti i
rotori hanno raggiunto il target. Durante il movimento i limiti del blocco
vengono adattati al target; quando questo è raggiunto, vengono ripristinati ai
limiti impostati alla costruzione.

```csharp
if (antenna.go(90))
{
    // Tutti i rotori risultano al target.
}
```

## Gruppi di rotori

Quando `name` individua un gruppo, `on()`, `off()` e `go()` agiscono su tutti i
suoi rotori. La proprietà `v` iniziale viene letta dal rotore principale
(oppure dal primo, se non ne è stato selezionato uno). La proprietà `a`
restituisce l'angolo del solo rotore principale.

Per avere una misura significativa, configurare un unico rotore principale nel
gruppo e mantenere coerenti verso, shift e limiti dei rotori che devono muoversi
insieme.
