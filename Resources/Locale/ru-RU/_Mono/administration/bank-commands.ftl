cmd-bankinspect-desc = Показать банковские балансы игрока по слотам персонажей.
cmd-bankinspect-help = {$command} <имя пользователя или GUID> [слот]
    Используйте номер слота из списка с bankcredit или bankdebit. Нумерация с 0.
cmd-bankinspect-header = Банковские балансы {$owner}:
cmd-bankinspect-row = Слот {$slot} | {$name} | ₮{$balance}{$selected}{$blocked}
cmd-bankinspect-selected = {" "}(выбран)
cmd-bankinspect-ironman = {" "}(Железный человек)
cmd-bankinspect-limit = Показаны первые {$limit} слотов. Для проверки другого слота введите его номер.
cmd-bankcredit-desc = Пополнить банковский счёт персонажа без изменения сбережений.
cmd-bankcredit-help = {$command} <имя пользователя или GUID> <слот> <сумма> <причина>
    Найдите слот через bankinspect. Введите положительное целое число.
cmd-bankdebit-desc = Списать средства с банковского счёта персонажа без изменения сбережений.
cmd-bankdebit-help = {$command} <имя пользователя или GUID> <слот> <сумма> <причина>
    Найдите слот через bankinspect. Введите положительное целое число.
cmd-bank-desc = Пополнить или списать средства. Для конкретного слота используйте bankinspect, затем bankcredit или bankdebit.
cmd-bank-help = {$command} <имя, GUID или сохранённое имя персонажа> <сумма со знаком> [причина]
    Положительное число для пополнения, отрицательное для списания, 0 для проверки. Изменение требует одного совпадения и причины.
cmd-checkbalance-desc = Имя пользователя или GUID: баланс выбранного персонажа. Уникальное имя персонажа: его баланс. Выбор слота через bankinspect.
cmd-checkbalance-help = {$command} <имя пользователя, GUID или сохранённое имя персонажа>
cmd-bank-hint-owner = Имя пользователя или GUID (уникальное имя персонажа только для bank и checkbalance)
cmd-bank-hint-slot = Слот персонажа из bankinspect
cmd-bank-hint-amount = Положительное целое число гельтов
cmd-bank-hint-signed = Положительное число для пополнения, отрицательное для списания, 0 для проверки
cmd-bank-hint-reason = Причина (записывается в журнал)
cmd-bank-invalid-slot = Используйте неотрицательный номер слота из bankinspect.
cmd-bank-invalid-amount = Введите целое число от 1 до 2147483647. Только bank принимает числа со знаком.
cmd-bank-invalid-reason = Укажите причину в одной строке (1-160 символов). Она записывается в журнал.
cmd-bank-ambiguous-owner = Найдено несколько совпадений. Используйте GUID аккаунта.
cmd-bank-ambiguous-profile = Укажите персонажа. Используйте слот из bankinspect с bankcredit или bankdebit.
cmd-bank-not-found = Аккаунт или слот персонажа не найден.
cmd-bank-unavailable = Невозможно изменить банковский баланс этого персонажа.
cmd-bank-ironman = Черта Железный человек блокирует снятие средств с этого счёта.
cmd-bank-disabled = Банковские вклады отключены.
cmd-bank-overflow = Пополнение превысит максимально допустимый баланс.
cmd-bank-insufficient = Недостаточно средств на банковском счёте! Сбережения не учитываются.
cmd-bank-conflict = Счёт занят или изменился. Перед повтором запустите bankinspect.
cmd-bank-error = Ошибка банковской операции! Проверьте журналы администрирования и баланс перед повтором.
cmd-bank-sync-failed = Баланс сохранён, но сессия игрока не обновлена. Не повторяйте операцию!
cmd-bank-balance = {$owner}, слот {$slot}: ₮{$balance}.
cmd-bank-applied = {$owner}, слот {$slot}: было ₮{$before}, стало ₮{$after}.
