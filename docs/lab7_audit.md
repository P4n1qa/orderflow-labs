# Lab 7 — test-suite health audit

Smell names follow the usual catalogue (Meszaros, *xUnit Test Patterns*; van Deursen et al., 2001). The S-numbers are the
list used in this audit (S1 Mystery Guest, S2 Resource Optimism, S3 General Fixture, S4 Eager Test, S5 Assertion Roulette,
S6 Conditional Test Logic, S7 Magic Number, S8 Sensitive Equality, S9 Sleepy Test, S10 Redundant/Duplicated Act,
S11 Obscure Test, S12 Over-specification, S13 Interacting Tests, S14 Exception Handling in a test, S15 Lazy Test,
S16 Indirect Testing, S17 Erratic Test, S18 Hard-coded environment).

| # | Smell | Project | Test | Evidence | Pillar harmed | Decision |
|---|---|---|---|---|---|---|
| 1 | S10 | Domain.Tests | Every_scheme_keeps_the_base_postcondition | `scheme.VatFor(taxable)` called twice: once in `act`, once again for the range | maintainability | fixed (7baeb91) |
| 2 | S7 | Dispatch.Tests | D4_on_a_weekend_morning_is_collected_on_Monday | `[InlineData(19)] [InlineData(20)]` — day numbers instead of Sat/Sun | maintainability | fixed (4db3a3f) |
| 3 | S9 | Integration.Tests | Two_dispatches… (CarrierSpy.WaitUntilHeld) | `await Task.Delay(5)` polling loop | fast feedback, resistance to refactoring (timing) | fixed (6e5186a) |
| 4 | S1 | Smoke | Paid_order_has_an_invoice | `/api/orders/2/invoice` — "order 2 is paid" lives in SeedData, not in the test | maintainability | keep |
| 5 | S7 | Smoke | Unknown_order_returns_404 | `/api/orders/9999` | maintainability | keep |
| 6 | S15 | Smoke | Application_starts_and_lists_products | `Assert.True(products.GetArrayLength() > 0)` | protection against regressions | keep (smoke by design) |
| 7 | S13 | Smoke | the whole class | one `IClassFixture<OrderFlowFactory>`: one database for all seven tests; Valid_order_is_created_as_draft writes to it | resistance to refactoring | keep |
| 8 | S3 | Application.Tests | all 19 tests | `InMemoryStore.WithDemoData()` — 2 customers, 6 products for every test | maintainability | keep (described below) |
| 9 | S8 | Dispatch.Tests | CanDispatch_refuses_every_status_but_paid | exact reason strings | resistance to refactoring | keep: the reasons are what the API returns to the user |
| 10 | S14 | Integration.Tests | Two_dispatches_that_both_read_the_order_as_paid_ship_it_once | `try { await task; } catch (Exception e)` in Settle | maintainability | keep: two outcomes of two tasks have to be collected |
| 11 | S6 | Domain.Tests | SchemesAndAllowedAmounts | nested `foreach` building the theory data | maintainability | keep: loops build data, not assertions |
| 12 | S3 | Quote.SuiteC | all tests | shared `Example1Lines` and one web host per class | maintainability | keep (the suite under study in lab 5) |
| 13 | S2 | Quote.SuiteC, Smoke | OrderFlowFactory.Dispose | `try { File.Delete(_dbPath); } catch { }` | — | keep: best-effort clean-up of a temp file |
| 14 | S18 | Domain.Tests | Policy | `Number => 9` fixed, while Dispatch.Tests reads ORDERFLOW_VARIANT | resistance to refactoring | keep; CI now sets ORDERFLOW_VARIANT=9 |
| 15 | S4 | Integration.Tests | Longest_happy_path… | six assertions on one act | — | keep: the longest happy path is meant to check everything the act changed |

## The one kept on purpose: S3 General Fixture in OrderServiceTests

Every test of OrderServiceTests starts from `InMemoryStore.WithDemoData()`, two customers and six products, though most
tests use one customer and one or two products. Fixing it means a builder per test (`Given.Product(6, stock: 40)`) and
rewriting 19 tests that were rewritten only a lab ago; the fixture is twelve lines, documented, immutable per test (a new
store for every test), and none of the tests reads a value it did not set up by name. The cost (an afternoon and a fresh
diff of a suite that is green and stable) buys only shorter set-up, so it is not worth it now.
