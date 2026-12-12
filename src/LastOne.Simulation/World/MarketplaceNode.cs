using LastOne.Application.Contracts;
using LastOne.Domain;
using LastOne.Simulation.Engine;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Simulation.World;

/// <summary>
/// A marketplace: it shows a stock number, takes orders against it, tells Merkez by webhook and listens to
/// Merkez's events. It only ever knows what it was last told, plus its own sales since.
/// </summary>
internal sealed class MarketplaceNode
{
    private readonly Scheduler _scheduler;
    private readonly Trace _trace;
    private readonly ScenarioSettings _settings;
    private readonly SimRandom _random;
    private readonly NetworkDelay _delay;
    private readonly MerkezNode _merkez;
    private readonly SimIds _ids;
    private readonly SafetyStock _safetyStock;
    private readonly Dictionary<int, SimOrder> _orders = [];
    private int _knownVersion;

    public MarketplaceNode(
        MarketplaceId id,
        Scheduler scheduler,
        Trace trace,
        ScenarioSettings settings,
        SimRandom random,
        NetworkDelay delay,
        MerkezNode merkez,
        SimIds ids)
    {
        Id = id;
        _scheduler = scheduler;
        _trace = trace;
        _settings = settings;
        _random = random;
        _delay = delay;
        _merkez = merkez;
        _ids = ids;
        _safetyStock = new SafetyStock(settings.SafetyStock);
        Shown = _safetyStock.Shown(settings.InitialStock);
    }

    public MarketplaceId Id { get; }

    /// <summary>The stock number customers see.</summary>
    public int Shown { get; private set; }

    public IEnumerable<SimOrder> Orders => _orders.Values;

    /// <summary>Webhooks (including duplicate copies) that are on the wire to Merkez.</summary>
    public int RequestsInFlight { get; private set; }

    private string Name => Names.Of(Id);

    public void CustomerArrives(int customer)
    {
        if (Shown <= 0)
        {
            _trace.Add(TraceKinds.CustomerTurnedAway, e => e with { Order = customer, Marketplace = Name });
            return;
        }

        Shown--;
        var reserveFirst = _settings.Layers.CentralReservation;
        var order = new SimOrder(
            new OrderRef(Id, customer),
            _scheduler.Now,
            reserveFirst ? OrderState.Pending : OrderState.Confirmed);
        _orders[customer] = order;
        _trace.Add(TraceKinds.OrderPlaced, e => e with { Order = customer, Marketplace = Name, Shown = Shown });
        if (!reserveFirst)
        {
            _trace.Add(TraceKinds.OrderConfirmed, e => e with { Order = customer, Marketplace = Name });
        }

        var message = new OrderMessage(_ids.Next(), order.Ref, reserveFirst ? OrderIntent.Reserve : OrderIntent.BookSale);
        SendWebhook(order, message, attempt: 1);
        _scheduler.After(_settings.Timing.OrderTimeoutMs, () => GiveUpWaiting(order));
    }

    public void OnEvent(MerkezEvent message)
    {
        if (_settings.Layers.StockEvents)
        {
            ApplyStock(message.Available, message.Version, isPoll: false);
        }

        if (message.Order is { } orderRef && orderRef.Marketplace == Id
            && _orders.TryGetValue(orderRef.Number, out var order))
        {
            if (!order.IsSettled)
            {
                ApplyVerdict(order, message.Kind);
            }
            else if (message.Kind == MerkezEventKind.SaleUnfulfillable && order.State == OrderState.Confirmed)
            {
                // The seller cancels an order the marketplace already settled: the customer loses it anyway.
                order.State = OrderState.Cancelled;
                _trace.Add(TraceKinds.OrderCancelled, e => e with { Order = orderRef.Number, Marketplace = Name, Note = "outOfStock" });
            }
        }
    }

    /// <summary>Asks Merkez for the stock level now and every poll interval after.</summary>
    public void StartPolling(Func<bool> keepGoing, int firstAfterMs)
    {
        void PollOnce()
        {
            if (!keepGoing())
            {
                return;
            }

            _scheduler.After(Http(), () =>
            {
                var level = _merkez.Poll();
                if (level is { } l)
                {
                    _scheduler.After(Http(), () => ApplyStock(l.Available, l.Version, isPoll: true));
                }
            });
            _scheduler.After(_settings.Timing.PollIntervalMs, PollOnce);
        }

        _scheduler.After(firstAfterMs, PollOnce);
    }

    private void ApplyVerdict(SimOrder order, MerkezEventKind kind)
    {
        order.SettledAt = _scheduler.Now;
        var number = order.Ref.Number;
        switch (kind)
        {
            case MerkezEventKind.SaleBooked:
                break;
            case MerkezEventKind.StockReserved:
                order.State = OrderState.Confirmed;
                order.WasConfirmed = true;
                _trace.Add(TraceKinds.OrderConfirmed, e => e with { Order = number, Marketplace = Name });
                break;
            case MerkezEventKind.ReservationRejected:
                order.State = OrderState.Rejected;
                _trace.Add(TraceKinds.OrderRejected, e => e with { Order = number, Marketplace = Name });
                break;
            case MerkezEventKind.SaleUnfulfillable:
                order.State = OrderState.Cancelled;
                _trace.Add(TraceKinds.OrderCancelled, e => e with { Order = number, Marketplace = Name, Note = "outOfStock" });
                break;
        }
    }

    private void GiveUpWaiting(SimOrder order)
    {
        if (order.IsSettled)
        {
            return;
        }

        order.SettledAt = _scheduler.Now;
        order.TimedOut = true;
        var number = order.Ref.Number;
        if (order.State == OrderState.Pending)
        {
            order.State = OrderState.Cancelled;
            _trace.Add(TraceKinds.OrderCancelled, e => e with { Order = number, Marketplace = Name, Note = "timeout" });
        }
        else
        {
            // Layers 0-1: the order is already confirmed; nobody knows whether a unit backs it.
            _trace.Add(TraceKinds.OrderUnanswered, e => e with { Order = number, Marketplace = Name });
        }
    }

    /// <summary>
    /// A newer picture replaces the shown number, wiping out local sales Merkez has not counted yet; that is
    /// exactly how a stale stock push re-opens sales. A poll at the same version also resets the number,
    /// because a poll is "what Merkez has right now".
    /// </summary>
    private void ApplyStock(int available, int version, bool isPoll)
    {
        if (version < _knownVersion || (version == _knownVersion && !isPoll))
        {
            return;
        }

        _knownVersion = version;
        var shown = _safetyStock.Shown(available);
        if (shown == Shown)
        {
            return;
        }

        Shown = shown;
        _trace.Add(TraceKinds.MarketplaceStock, e => e with
        {
            Marketplace = Name,
            Shown = shown,
            Version = version,
            Note = isPoll ? "poll" : "event",
        });
    }

    private void SendWebhook(SimOrder order, OrderMessage message, int attempt)
    {
        if (order.IsSettled)
        {
            return;
        }

        var answered = false;
        _trace.Add(TraceKinds.HttpSent, e => e with
        {
            Message = SimIds.ToNumber(message.MessageId),
            Order = order.Ref.Number,
            Marketplace = Name,
            MessageKind = Names.Of(message.Intent),
            Note = attempt > 1 ? "retry" : null,
        });
        Deliver(message, accepted =>
        {
            if (answered)
            {
                return;
            }

            answered = true;
            if (!accepted)
            {
                _trace.Add(TraceKinds.HttpRefused, e => e with { Message = SimIds.ToNumber(message.MessageId), Order = order.Ref.Number, Marketplace = Name });
                _scheduler.After(_settings.Timing.RetryBackoffMs, () => SendWebhook(order, message, attempt + 1));
            }
        });

        if (_settings.Fault == FaultKind.Duplicate && _random.Chance(_settings.Faults.DuplicateChance))
        {
            _trace.Add(TraceKinds.HttpSent, e => e with
            {
                Message = SimIds.ToNumber(message.MessageId),
                Order = order.Ref.Number,
                Marketplace = Name,
                MessageKind = Names.Of(message.Intent),
                Duplicate = true,
            });
            Deliver(message, _ => { });
        }

        _scheduler.After(_settings.Timing.ClientTimeoutMs, () =>
        {
            if (answered)
            {
                return;
            }

            answered = true;
            _trace.Add(TraceKinds.HttpTimeout, e => e with { Message = SimIds.ToNumber(message.MessageId), Order = order.Ref.Number, Marketplace = Name });
            _scheduler.After(_settings.Timing.RetryBackoffMs, () => SendWebhook(order, message, attempt + 1));
        });
    }

    /// <summary>One webhook copy over the network, and Merkez's answer back.</summary>
    private void Deliver(OrderMessage message, Action<bool> onAnswer)
    {
        RequestsInFlight++;
        _scheduler.After(Http(), () =>
        {
            RequestsInFlight--;
            _merkez.Receive(message, accepted => _scheduler.After(Http(), () => onAnswer(accepted)));
        });
    }

    private int Http() => _settings.Timing.Http.Draw(_random) + _delay.Extra();
}
