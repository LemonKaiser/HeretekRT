cmd-safetybox-database-error = Ошибка базы данных при выполнении {$command}. Проверьте журналы администрирования.
cmd-safetybox-withdrawn = Изъята
cmd-safetybox-none = нет
cmd-safetybox-row = {$id} | слот {$slot} | {$proto} | {$state} | предметов: {$items} | метка: {$label}
cmd-listsafetyboxes-desc = Показать ячейки одного аккаунта по всем слотам персонажей, начиная с последних.
cmd-listsafetyboxes-help = {$command} <локальное имя пользователя или GUID> [курсор]
    Выполните команду следующей страницы для старых ячеек. Для подробностей используйте inspectsafetybox с полным GUID ячейки.
cmd-listsafetyboxes-hint-owner = Локальное имя пользователя или GUID
cmd-listsafetyboxes-hint-cursor = Курсор с предыдущей страницы
cmd-listsafetyboxes-invalid-cursor = Скопируйте положительное целое число из строки следующей страницы или пропустите курсор.
cmd-listsafetyboxes-unknown-player = Локальное совпадение не найдено. Попробуйте GUID игрока.
cmd-listsafetyboxes-empty = На этой странице нет ячеек.
cmd-listsafetyboxes-header = Ячейки {$owner}:
cmd-listsafetyboxes-next = Следующая страница: {$command} {$owner} {$cursor}
cmd-inspectsafetybox-desc = Показать владельца, состояние, количество предметов и даты ячейки.
cmd-inspectsafetybox-help = {$command} <полный GUID ячейки из listsafetyboxes>
cmd-inspectsafetybox-hint-id = Полный GUID ячейки
cmd-inspectsafetybox-not-found = Ячейка с таким ID не найдена.
cmd-inspectsafetybox-result =
    {$box}
    Владелец: {$owner} | Имя при покупке: {$name}
    Куплена: {$purchased} | Последнее изъятие: {$withdrawn} | Раунд изъятия: {$round}
cmd-cleanstalesafetyboxes-desc = Удалить пустые ячейки, изъятые более указанного числа дней назад.
cmd-cleanstalesafetyboxes-help = {$command} <дни>
    Пример: {$command} 7 удаляет пустые ячейки, изъятые более 7 дней назад.
cmd-cleanstalesafetyboxes-hint-days = Дни (например, 7)
cmd-cleanstalesafetyboxes-invalid-days = Количество дней должно быть положительным целым числом.
cmd-cleanstalesafetyboxes-searching = Поиск пустых ячеек, изъятых более {$days} дней назад.
cmd-cleanstalesafetyboxes-deleted = Удалено устаревших ячеек: {$count}.
