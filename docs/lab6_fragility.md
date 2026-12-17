# Звіт про крихкість (лабораторна робота 6, завдання 5)

Варіант 9: регресія B3 (скасування знову забирає запас, а не відновлює його), рефакторинг O4 (один рядок формату для дати й часу в номері замовлення).
Поставлений набір — тег lab6-as-received у другій робочій копії (git worktree add ../orderflow-shipped lab6-as-received); мій набір — гілка lab6 після завдання 4.
Кожну зміну застосовано до src/OrderFlow.Application/OrderService.cs в обох теках по одній і скасовано git checkout перед наступною.

| Зміна | Поставлений набір (17 тестів) | Мій набір (19 тестів) |
|---|---|---|
| R1 перейменування AddLineCoreAsync, PlaceCoreAsync, PlaceAndSaveAsync | червоний: The_core_method_merges_a_repeated_product_into_the_existing_line | зелений |
| R2 отримання клієнта перед циклом перевірки запасів | червоний: Placing_talks_to_the_store_the_gateway_and_the_store_again_in_that_order | зелений |
| R3 пошук наявного рядка перед пошуком товару | червоний: The_same_product_twice_is_looked_up_twice_and_merged_into_one_line | зелений |
| R4 тіло PromoAppliesAsync у приватний PromoAppliesCoreAsync | червоний: Paying_issues_the_invoice_with_the_discount_the_service_says_applies | зелений |
| O4 один рядок формату $"OF-{utc:yyyyMMdd-HHmmss}…" | зелений | зелений |
| Мій: відновлення запасу в CancelAsync виділено в приватний RestoreStockAsync (зберігає статуси, з яких запас повертається, і суму, на яку він зростає) | зелений | зелений |
| B3 (product.Stock -= line.Quantity у CancelAsync) | червоний: Cancelling_a_placed_order_restores_the_stock_and_saves | червоний: Cancelling_a_placed_order_restores_the_stock |

## Червоні клітинки

**R1, поставлений набір.** The_core_method_merges_a_repeated_product_into_the_existing_line дістає приватний метод рефлексією за ім'ям "AddLineCoreAsync"; після перейменування GetMethod повертає null і тест падає з NullReferenceException. Тест зчеплений з ім'ям приватного методу. Хибнопозитивний: поведінка не змінилася. Мав би перевіряти публічний шлях: CreateAsync з тим самим товаром двічі дає один рядок із сумою кількостей.

**R2, поставлений набір.** Placing_talks_to_the_store_the_gateway_and_the_store_again_in_that_order задає MockSequence: GetOrder, GetProduct, GetCustomer, Send, Save. Після перенесення GetCustomer опинився перед GetProduct, мок у послідовності повернув null, лист не пішов: «Expected invocation on the mock once, but was 0 times: e => e.SendAsync(…)». Тест зчеплений з порядком викликів. Хибнопозитивний: справжнє сховище повернуло б клієнта за будь-якого порядку, і клієнт отримав би той самий лист. Мав би перевіряти стан (замовлення Placed, час із годинника) і один лист клієнтові з номером замовлення.

**R3, поставлений набір.** The_same_product_twice_is_looked_up_twice_and_merged_into_one_line перевіряє GetProductAsync Times.Exactly(2): «Expected invocation on the mock exactly 2 times, but was 1 times». Тест зчеплений з кількістю викликів стаба. Хибнопозитивний: рядок той самий, кількість 5, рефакторинг лише зекономив зайвий запит. Мав би перевіряти тільки один рядок із кількістю 5 (друга половина цього ж тесту).

**R4, поставлений набір.** Paying_issues_the_invoice_with_the_discount_the_service_says_applies стабує віртуальний PromoAppliesAsync через Mock<OrderService> { CallBase = true }. Після R4 InvoiceTotalsAsync викликає приватний PromoAppliesCoreAsync, стаб обходиться, мок сховища повертає 0 попередніх замовлень, і знижка стає 180 замість 120: «Expected order.Invoice.Discount to be 120.00M …, but found 180.00M». Тест зчеплений із застабованим методом самого сервісу. Хибнопозитивний: для Боба з попереднім замовленням справжня поведінка — 120. Мав би оформити попереднє замовлення через сервіс над фейковим сховищем і перевірити рахунок-фактуру (так зроблено в моєму наборі двома тестами).

**B3, обидва набори.** Справжній червоний: скасування зменшує запас удруге (40 − 2 − 2 = 36 замість 40). Поставлений тест Cancelling_a_placed_order_restores_the_stock_and_saves і мій Cancelling_a_placed_order_restores_the_stock обидва дивляться на запас товару — стан, тому обидва ловлять регресію з правильної причини. Прогалини для B3 немає в жодному наборі, тож додатковий тест не знадобився.

## Чотири стовпи

| Стовп | Поставлений набір | Мій набір |
|---|---|---|
| Захист від регресій | Середній: B3 помічено, але регресію B4 (>= замість > у терміні чернетки) ніхто не помітив, бо тести брали дати з DateTime.UtcNow (завдання 4, крок 2). | Високий: B3 помічено тестом стану, B4 помічено межовим тестом A_draft_can_still_be_placed_exactly_thirty_days_after_it_was_created. |
| Стійкість до рефакторингу | Низька: 4 з 6 рефакторингів (R1–R4) дали 4 хибнопозитивні результати. | Висока: R1–R4, O4 і мій рефакторинг — усі зелені. |
| Швидкий зворотний зв'язок | Середній: 17 тестів за ~230 ms (Moq будує проксі для кожного тесту). | Високий: 19 тестів за ~110 ms; окремі тести < 1 ms, решта — прогрів JIT. |
| Супроводжуваність | Низька: 3 моки на клас, 4 стаби в конструкторі, MockSequence, рефлексія, статичний гачок і ручне складання замовлень через StoredOrder. | Висока: один фейк (Fakes.cs, перевикористовується), шпигун з трьома твердженнями, годинник; дані готуються через сервіс, тести 6–12 рядків. |

**Цінність за правилом множення.** Поставлений: середній × низька × середній × низька = низька — кожен рефакторинг коштує хибної тривоги. Мій: високий × висока × високий × висока = висока.
