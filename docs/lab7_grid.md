# Lab 7 — the grid (variant 9: H = 15, E = 2,000, X = 2)

Cyclomatic complexity: 1 + simple predicates (if, ?:, ??, ||, &&, loop; `is A or B` = 2).

| Code | CC | Domain significance | Collaborators | Quadrant | Test |
|---|---|---|---|---|---|
| DispatchService.DispatchAsync | 15 | high: implements D1–D7 | 4: DbContext, HttpClient, IEmailSender, DateTime.UtcNow (implicit) | overcomplicated | none as it is; split |
| DispatchService.QueueAsync | 1 | low: one query (only the order "oldest payment first" is policy) | 1: DbContext | controller | integration |
| OrderService.PlaceAsync + callees | 18 | high: placing rules, stock, promo | 4: IOrderFlowStore, IEmailSender, IClock, StockGate | overcomplicated | unit over fakes (lab 6); the quadrant asks for a split |
| Pricing.Calculate + helpers | 7 | high: discount, shipping, VAT | 0 | domain model | unit |
| Loyalty.PointsFor | 3 | high: L1–L5 | 0 | domain model | unit |
| Order (as shipped) | 1 | low: anemic, only properties | 0 | trivial | none |
| EfStore | 21 (sum of 10 methods; SearchOrdersAsync 6) | low: translation to SQL | 2: DbContext, SeedData (static) | controller | integration |
| CarrierSandbox.Book | 3 | low: stand-in of the carrier | 2: IClock, shared queue | controller | integration (smoke) |

## DispatchAsync: responsibilities (lines of src/OrderFlow.Infrastructure/DispatchService.cs at lab7-as-received)

| Lines | Group | Does | Predicted home | Actual home (task 2) |
|---|---|---|---|---|
| 18–19 | read | loads order + customer, lines, invoice, shipment; NotFound | controller via IOrderFlowStore | DispatchService (Application) → store.GetOrderAsync |
| 20–23 | decide D1 | paid and not yet dispatched | Order.CanDispatch | Order.CanDispatch |
| 25 | time | DateTime.UtcNow | controller via IClock | DispatchService: clock.UtcNow |
| 26–27 | decide D2 | parcels = ceil(items / P) | Dispatching | Dispatching.Parcels |
| 28–29 | decide D5 | international or not | Dispatching | Dispatching.IsInternational |
| 30–31 | decide D3 | express / standard | Dispatching | Dispatching.ServiceLevel |
| 33–35 | decide D4 | collection day (H, weekend) | Dispatching | Dispatching.CollectionDay |
| 36 | decide D5 | transit days (+X abroad) | Dispatching | Dispatching.TransitDays |
| 37–39, 74–79 | decide D6 | promised date in business days | Dispatching + BusinessDays | Dispatching.Plan, BusinessDays.Add |
| 41–45 | book | HTTP POST to carrier, parse booking | port + adapter | ICarrierGateway / HttpCarrierGateway |
| 47–58 | write (D7) | new Shipment, status Shipped, ShippedAt | Order.Dispatch | Order.Dispatch |
| 59 | write | SaveChangesAsync | controller via store | DispatchService → store.SaveChangesAsync |
| 61–63 | notify (D7) | e-mail with tracking number and date | controller via IEmailSender | DispatchService → email.SendAsync |
