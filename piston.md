# Classe `Piston`

`Piston` è un wrapper per comandare uno o più pistoni lineari di *Space
Engineers* come un unico attuatore. Può risolvere un singolo pistone per nome
oppure tutti i pistoni di un gruppo; consente di estenderli, ritrarli,
arrestarli e richiedere una posizione.

La classe è annidata in `Program` ed è pensata per essere usata all'interno di
uno script Programmable Block. Dipende da `MyGTS`, `getBlocks` e `L`, oltre a
`MyIni` per leggere i Custom Data.

## Creazione

```csharp
Piston lift = new Piston("Lift pistons", min: 0f, max: 20f);
```

Il parametro `name` viene cercato prima come nome di un blocco; se non viene
trovato, viene cercato come nome di un gruppo. Il gruppo deve contenere almeno
un pistone e non deve contenere altri tipi di blocco.

| Parametro | Significato |
| --- | --- |
| `name` | Nome esatto di un pistone oppure di un gruppo di pistoni. |
| `min` | Limite inferiore di corsa, in metri. Se negativo, viene usato il `LowestPosition` del primo pistone. |
| `max` | Limite superiore di corsa, in metri. Se negativo, viene usato `HighestPosition` del primo pistone moltiplicato per il numero di pistoni. |

Durante la creazione, i limiti calcolati vengono assegnati ai pistoni. Il valore
`max` viene poi ripartito in ordine tra i pistoni, senza superare
`HighestPosition` di ciascuno; `min` viene invece passato a ciascun pistone.
Vedi [Limiti e avvertenze](#limiti-e-avvertenze) prima di usare gruppi con
corse o limiti diversi.

Se il nome non individua un blocco né un gruppo valido, o il gruppo è vuoto,
il costruttore genera `InvalidOperationException`. Se il gruppo contiene un
blocco non pistone, genera anch'esso `InvalidOperationException`. Un nome che
corrisponde a un singolo blocco del tipo sbagliato può invece fallire durante
il cast a `IMyPistonBase`.

## Proprietà

| Proprietà | Descrizione |
| --- | --- |
| `x` | Posizione aggregata: somma le posizioni dei pistoni principali. Ogni posizione è arrotondata a un decimo di metro. I pistoni paralleli non contribuiscono alla somma. |
| `v` | Velocità logica firmata memorizzata dal wrapper. Assegnarla aggiorna il valore memorizzato negli handler principali; per avviare il movimento chiamare `on()`, `extend()` o `retract()`. |
| `MinLimit`, `MaxLimit` | Limiti aggregati memorizzati dal wrapper, corretti in base agli override individuali dei pistoni principali. Non sono letture aggiornate dei limiti dei blocchi. |
| `OneByTime` | Se `true` (predefinito), `on()` muove un pistone principale alla volta. Se `false`, muove contemporaneamente tutti quelli che possono procedere nella direzione richiesta. |

## Metodi

### `extend()` e `retract()`

Avviano il movimento rispettivamente in estensione o in retrazione usando il
modulo della velocità `v` memorizzata. Con `v == 0` non viene impostata una
velocità di movimento utile.

### `on(float velocity)` e `on()`

Abilitano i pistoni e impostano la velocità. Il segno indica la direzione:
positivo per estendere, negativo per ritrarre. `on()` usa il valore corrente di
`v`. I pistoni configurati come paralleli seguono il pistone principale a cui
sono associati.

Con `OneByTime == true`, i movimenti positivi vengono assegnati al primo
pistone principale disponibile; quelli negativi vengono cercati a partire
dall'ultimo. Con `OneByTime == false`, si muovono tutti i pistoni disponibili.

### `off()`

Disabilita i pistoni principali e quelli paralleli associati. Non azzera `v`.

### `go(float x)`

Richiede di raggiungere la posizione aggregata `x`, in metri. Il target viene
distribuito sui pistoni principali in base ai loro limiti `max`. I pistoni
principali vengono comandati in sequenza: il successivo riceve il comando
quando il precedente risulta arrivato al proprio target. Ogni pistone parallelo
riceve il target del proprio principale.

Per i pistoni principali viene usata la velocità memorizzata nei rispettivi
handler (aggiornata da `Piston.v`). Ogni handler parallelo usa invece la
propria velocità memorizzata: assegnare `Piston.v` non aggiorna direttamente
la velocità dei paralleli.

Il metodo non attende il completamento: chiamarlo periodicamente, per esempio
da `Main`, e controllare il valore restituito. Restituisce `true` quando tutti
gli handler coinvolti riportano di aver raggiunto il target; altrimenti
restituisce `false`.

```csharp
if (lift.go(8f))
{
    // Il target risulta raggiunto.
}
```

### `getPistonObj()`

Restituisce la lista interna degli handler principali. È un accesso avanzato:
la lista è mutabile e le modifiche possono alterare il comportamento di
`Piston`. Non include direttamente gli handler paralleli.

## Pistoni paralleli

Per associare pistoni che devono seguire lo stesso movimento, inserire nei
`CustomData` del pistone principale:

```ini
[Piston]
parallel=Nome pistone o nome gruppo
```

Il nome viene cercato prima come singolo blocco e poi come gruppo. I pistoni
paralleli ricevono la stessa velocità e lo stesso target del principale. La
posizione aggregata `x` considera soltanto i pistoni principali.

## Limiti individuali nei Custom Data

I limiti di un singolo pistone possono essere impostati nella sua sezione
`[Piston]`:

```ini
[Piston]
min=2.5
max=8
```

I valori sono in metri e sovrascrivono, per quel pistone, i limiti ricevuti dal
costruttore o calcolati per il gruppo. Le chiavi sono indipendenti: se una è
omessa, per quel limite resta in uso il valore ereditato. La stessa
configurazione vale per i pistoni paralleli, leggendo i Custom Data del singolo
blocco.

`max` non può superare `HighestPosition`: un valore più alto viene limitato al
massimo fisico e segnalato nel log. Valori non numerici o un `min` fuori dai
limiti fisici vengono segnalati e ignorati; un `max` inferiore al minimo
fisico viene invece ignorato. Se `min` risulta maggiore di `max`, vengono
usati i limiti ereditati.

## Inversione

Per invertire un pistone, impostare `reverse=true` nei suoi `CustomData`. La
stessa configurazione vale per i pistoni paralleli.

```ini
[Piston]
reverse=true
```

Le due opzioni possono essere specificate nella stessa sezione. Il contenuto
deve essere INI valido; in caso contrario viene scritto un errore nel log e la
configurazione di quel blocco viene ignorata. Il vecchio formato testuale libero
non viene più interpretato.

## Limiti e avvertenze

- Il calcolo automatico di `max` presume pistoni con corse uguali. Con corse
  diverse, la posizione aggregata e la distribuzione dei target possono non
  corrispondere alla corsa totale disponibile.
- `min` è applicato a ogni pistone, mentre `x` è la somma delle posizioni:
  valori diversi da zero non rappresentano automaticamente un limite minimo
  aggregato.
- `go()` con pistoni invertiti confronta il target trasformato con una
  posizione già trasformata; il controllo di raggiungimento e la direzione
  possono quindi essere errati. Verificare questo caso prima dell'uso.
- I limiti dei blocchi vengono modificati durante la costruzione e da `go()`;
  la classe non ripristina automaticamente i valori precedenti.
- I blocchi dichiarati tramite `parallel` non ricevono la stessa validazione
  del gruppo principale: assicurarsi che siano pistoni validi.