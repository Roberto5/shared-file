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
LockRotorAfterMovement=true
```

Tutte le chiavi sono facoltative:

| Chiave | Tipo | Descrizione |
| --- | --- | --- |
| `reverse` | Booleano | Inverte il verso logico del rotore e il segno della velocità fisica. Predefinito: `false`. |
| `shift` | Intero | Correzione angolare in gradi, applicata alla lettura e al target. Predefinito: `0`. |
| `main` | Booleano | Se `true`, seleziona questo rotore come principale del gruppo; la proprietà `a` legge l'angolo da questo rotore. Ha effetto solo quando `name` identifica un gruppo. |
| `LockRotorAfterMovement` | Booleano | Se `true`, blocca il rotore con `RotorLock` quando viene disabilitato dopo il movimento. Predefinito: `false`. |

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
| `LockRotorAfterMovement` | Se letto, restituisce l'impostazione del rotore principale; se assegnato, imposta il valore su tutti i rotori gestiti. Predefinito: `false`, salvo override nei Custom Data. |
| `debugMode` | Campo statico disponibile per la modalità debug. |

### `RotorHandler.angle` (interno)

È la lettura dell'angolo fisico del rotore convertita da radianti a gradi,
arrotondata all'intero più vicino, corretta con `shift` e normalizzata
nell'intervallo `0`–`359`. Non applica l'inversione (`reverse`): questa viene
applicata dalla proprietà logica `Rotor.a`.

La proprietà appartiene all'handler interno del rotore e non è esposta come
API pubblica. `RotorHandler.go()` la usa per calcolare l'errore angolare e
decidere il movimento; per leggere l'angolo del rotore principale dall'esterno
si usa `Rotor.a`.

## Metodi

### `on(float velocity)` e `on()`

Abilitano tutti i rotori e impostano la velocità. Il segno indica la direzione;
`reverse=true` inverte il segno usato sul blocco. Se un rotore è bloccato,
`on()` lo sblocca prima di applicare la velocità. `on()` senza argomenti
riutilizza il valore corrente di `v`. La velocità viene espressa in RPM.

### `off()`

Disabilita tutti i rotori senza modificare la velocità memorizzata. Se
`LockRotorAfterMovement` è attivo, blocca anche il rotore con `RotorLock`.

### Blocco dopo il movimento

È possibile impostare l'opzione dopo la creazione dell'oggetto:

```csharp
Rotor antenna = new Rotor("Antenna");
antenna.LockRotorAfterMovement = true;
```

In alternativa, impostare `LockRotorAfterMovement=true` nei Custom Data di
ciascun rotore. Questa configurazione viene letta individualmente: nei gruppi
può quindi variare tra i blocchi. Assegnare la proprietà `Rotor` dopo la
costruzione applica invece lo stesso valore a tutti i rotori gestiti; il getter
restituisce il valore del rotore principale (o del primo, se non specificato).
Quando l'opzione è attiva, `off()` blocca il rotore e `on()` lo sblocca prima di
avviare un nuovo movimento.

### `go(int angle)`

Richiede a tutti i rotori di raggiungere `angle`, espresso in gradi. Il target
viene corretto per `reverse` e `shift` e normalizzato in un giro completo. Il
metodo calcola la direzione tenendo conto dell'errore angolare e dei limiti
configurati, quindi chiama `RotateToAngle` con `CW` o `CCW` esplicito; non usa
`AUTO`. Prima del comando abilita il rotore, lo sblocca se necessario e applica
la velocità scelta. Se la velocità supera 2 RPM, viene ridotta a 2 RPM quando
l'errore angolare è inferiore a 40 gradi.

`go()` non attende il completamento: chiamarlo periodicamente, per esempio da
`Main`, finché restituisce `true`. Il risultato è `true` solo quando tutti i
rotori hanno raggiunto il target. Quando il target è raggiunto, il rotore viene
disabilitato e i limiti vengono ripristinati a quelli impostati alla costruzione.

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
