expedition-district-title = Грузовой район (общий)
expedition-district-industrial = Промышленная зона (общая)
expedition-district-evacuation = Зона эвакуации (общая)
expedition-district-cordon = Медицинский кордон (общий)
expedition-district-orders = Общие контракты
expedition-district-no-orders = Нет открытых контрактов
expedition-district-job = [bold]{$location}    ${$reward}[/bold]
    {$task}
expedition-contract-hidden =
    { $count ->
        [one] [color=gray]{$count} скрытый модификатор[/color]
        [few] [color=gray]{$count} скрытых модификатора[/color]
       *[other] [color=gray]{$count} скрытых модификаторов[/color]
    }
expedition-contract-signal = В секторе {$sector} обнаружен грузовой маяк.
expedition-contract-north = Северная лаборатория
expedition-contract-south = Южный склад излишков
expedition-contract-warehouse = Зона приёмки склада
expedition-contract-collect = Забрать ${$reward}
expedition-contract-pending = По возвращении: ${$reward}
expedition-contract-earned = После эвакуации заберите ${$reward} на экспедиционной консоли своего корабля.
expedition-district-idle = Экспедиция недоступна.
expedition-medical-location = место проведения экспедиции
expedition-district-lab = Доставьте обратно синюю папку с документами.
expedition-district-surplus = Доставьте обратно красную книгу учёта продаж.
expedition-district-freight = Доставьте обратно жёлтую грузовую ведомость.
expedition-district-relay = Удерживайте передатчик до завершения загрузки.
expedition-district-override = Запустите дешифратор. Активируйте его ещё раз, когда он загорится.
expedition-district-jammer = Уничтожьте глушитель в глубине здания.
expedition-district-safe = Заберите деньги из кассы с зарплатой.
expedition-district-disarm = Обезвредьте бомбу за стеллажами.
expedition-district-charge-arrived = Обезвредьте бомбу в зоне приёмки склада!
expedition-folder-value = После эвакуации используйте предмет на запитанной экспедиционной консоли, чтобы получить ${$reward}.
expedition-relay-hold = Оставайтесь в пределах {$range} м от передатчика. Осталось {$seconds} с.
expedition-relay-progress = Загрузка: осталось {$seconds} с.
expedition-relay-lost = Загрузка прервана!
expedition-relay-stolen = Кто-то перехватил вашу загрузку!
expedition-safe-alarm = Сигнализация кассы на складе излишков! Касса откроется через {$seconds} с.
expedition-safe-wait = Откроется через {$seconds} с.
expedition-safe-unlocked = Открыто.
expedition-safe-ready = Касса открыта.
expedition-override-ready = Активируйте дешифратор сейчас!
expedition-override-start = Экран загорится через {$delay} с и будет гореть {$window} с.
expedition-override-wait = Экран загорится через {$seconds} с.
expedition-override-now = Экран погаснет через {$seconds} с.
expedition-override-early = Слишком рано, дешифратор сбросился!
expedition-jammer-smash = Вам придётся уничтожить его!
expedition-district-freight-arrived = Заберите жёлтую ведомость в зоне приёмки склада.
expedition-district-extract-first = Сначала эвакуируйтесь!
expedition-district-paid = Выплачено ${$reward}.
expedition-district-dropped = Руки заняты! ${$reward} у ваших ног.
expedition-district-launch = Отправиться
expedition-district-return = Эвакуироваться
expedition-district-distress = Отправить сигнал бедствия
expedition-district-distress-tooltip = Передаёт приблизительное местоположение корабля другим экипажам.
expedition-district-distress-cooldown = Передатчик ещё перезаряжается!
expedition-district-distress-no-recipients = Другие экипажи не могут принять сигнал!
expedition-district-distress-sent = Сигнал бедствия отправлен.
expedition-district-distress-alert =
    { $bearing ->
        [north] Сигнал бедствия с северной стороны района!
        [south] Сигнал бедствия с южной стороны района!
        [east] Сигнал бедствия с восточной стороны района!
        [west] Сигнал бедствия с западной стороны района!
       *[center] Сигнал бедствия из центра района!
    }
expedition-district-travel = Время в пути: {$seconds} с
expedition-district-entry-time = Отправление доступно ещё {$boarding}
expedition-district-exit-time = Экспедиция завершится через {$time}
expedition-district-warning = Через 5 минут корабли отправятся домой, с вами или без вас!
expedition-district-crew-ashore = Один из ваших пассажиров всё ещё находится за пределами корабля!
expedition-district-extract = Входящие рейсы закрыты. Возвращайтесь на корабль!
expedition-district-ended = Экспедиция окончена, корабли возвращаются домой.
expedition-district-north = Вооружённые мародёры на северной дороге у лаборатории!
expedition-district-south = Вооружённые мародёры на южной дороге у склада излишков!
expedition-district-west = Вооружённые мародёры на западной дороге!
expedition-district-east = Вооружённые мародёры на восточной дороге!
expedition-district-unavailable = Корабль сейчас не может совершить прыжок!
expedition-district-docked = Отстыкуйтесь перед прыжком!
expedition-district-blocked = Нет свободных мест для посадки!

salvage-dungeon-mod-freight-warehouse = Грузовой склад
salvage-faction-expedition-patrol = Патруль наёмников
expedition-squad-contact = Контакт, {$direction}!
expedition-squad-eyes = Вижу цель, {$direction}!
expedition-squad-hostile = Противник {$direction} от меня!
expedition-squad-reload = Перезаряжаюсь, прикройте!
expedition-squad-mag = Меняю магазин!
expedition-squad-empty = Патроны кончились!
expedition-squad-clear = Отойди, ты мешаешь!
expedition-squad-line = Не могу выстрелить!
expedition-squad-flank = Обойду с фланга!
expedition-squad-around = Обойду их!
expedition-squad-push = Продвигаюсь вперёд!
expedition-squad-moving = Прикройте, продвигаюсь!

expedition-squad-transmission = {$callsign}, {$message}
expedition-slate-one = Слейт-1
expedition-slate-two = Слейт-2
expedition-slate-three = Слейт-3
expedition-slate-four = Слейт-4
expedition-rook-one = Рук-1
expedition-rook-two = Рук-2
expedition-rook-three = Рук-3
expedition-rook-four = Рук-4
expedition-specops-contact = контакт, {$direction}.
expedition-specops-visual = вижу цель, {$direction}.
expedition-specops-hostile = противник {$direction} от меня.
expedition-specops-reload = перезаряжаюсь, прикройте мой сектор.
expedition-specops-mag = меняю магазин, возьмите мой сектор.
expedition-specops-masked = освободите линию огня.
expedition-specops-hold = не стреляю, линия огня перекрыта.
expedition-specops-flank = обхожу с фланга, отвлеките противника.
expedition-specops-offset = обхожу по дуге, держите сектор.
expedition-specops-bound = перемещаюсь перебежками, прикройте.
expedition-specops-advance = продвигаюсь, оставайтесь на позиции.
