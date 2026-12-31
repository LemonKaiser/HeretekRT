sandbox-planner = SS-N-40 | Планировщик ударов «Песочница»
sandbox-mode-Active = ИК+АРЛГСН+ИНС
sandbox-mode-SemiActive = ПАРГСН+ИНС
sandbox-mode-Passive = ПРГСН
sandbox-mode-Cursor = КУРСОР
sandbox-link = Радар-канал
sandbox-weave = Манёвр уклонения
sandbox-loiter = Барражирование
sandbox-tubes = ПУСКОВЫЕ
sandbox-tracks = ЦЕЛИ
sandbox-any = Любая
sandbox-company-any = Любая фракция
sandbox-company-only = Только
sandbox-company-exclude = Исключить
sandbox-flights = В ПОЛЁТЕ
sandbox-group = Группа
sandbox-launch = Залп
sandbox-launch-confirm = Подтвердить пуск
sandbox-mark = Точка наведения
sandbox-plot = Добавить точку
sandbox-center = По центру
sandbox-undo = Отменить
sandbox-retask = Загрузить план
sandbox-hold = Стоп
sandbox-resume = Продолжить
sandbox-attack = В атаку
sandbox-destroy = Самоликвидация
sandbox-destroy-confirm = Подтвердить подрыв
sandbox-ring = Кольца: {$range} м
sandbox-position = {$x}, {$y} | {$range} м
sandbox-tube-cooldown = {$index} | {$time} с
sandbox-tube-pair = 2x {$round}
sandbox-round-Empty = ПУСТО
sandbox-round-Legacy = 8К30
sandbox-round-BVK = БВК
sandbox-round-BVCM = БВКМ
sandbox-round-Atlant = АТЛАНТ
sandbox-locked = ЗАХВАТ | {$name}
sandbox-track = {$name} | {$range} м
sandbox-assigned = {$count}x {$track}
sandbox-min = Мин. {$count}
sandbox-max = Макс. {$count}
sandbox-min-tooltip = Пропускает цель, если ей нельзя выделить минимальное число ракет.
sandbox-max-tooltip = Ограничивает число ракет из залпа для этой цели.
sandbox-flight = {$number} | {$round} | {$phase} | {$time} с
sandbox-flight-flare = {$number} {$round}  {$phase}+ЛТЦ  {$time} с
sandbox-scope-flare = {$number} ЛТЦ
sandbox-telemetry = {$mode} {$target} | ЛТЦ: {$decoys} | ЦП: {$cost}
sandbox-processing = ЦП НАВЕДЕНИЯ  {$used}/{$max}
sandbox-launch-load = Пуск: +{$cost}
sandbox-upload-load = Загрузка: с {$old} до {$cost}
sandbox-cost = {$cost} ЦП на ракету
sandbox-active-tooltip = { sandbox-cost }
    Использует собственный радар и тепловые датчики, а при ослеплении диполями идёт по последнему курсу.
sandbox-semi-active-tooltip = { sandbox-cost }
    Наводится по захвату вашего корабля и следует последним курсом при потере захвата.
sandbox-passive-tooltip = { sandbox-cost }
    Наводится на излучение радара без предупреждения о пуске, затем переходит в активный режим, если цель замолкает.
sandbox-cursor-tooltip = { sandbox-cost }
    Управление выбранной группой ракет курсором без захвата цели.
sandbox-tube-Empty = Зарядите БВК, БВКМ или АТЛАНТ для использования этой пусковой.
sandbox-tube-Legacy = При смешанной загрузке консоль управления огнём сначала выпускает 8К30.
sandbox-tube-BVK = Обычная боеголовка, прочнее БВКМ, но без ложных целей.
sandbox-tube-BVCM = ЛТЦ: +{$cost} ЦП на ракету
    Та же боеголовка, что у БВК, но с парными ложными целями и корпусом, который сбивается с одного попадания.
sandbox-tube-Atlant = ЛТЦ: +{$cost} ЦП на ракету
    Ядерная боеголовка срабатывает и при самоликвидации.
sandbox-link-tooltip = { sandbox-cost }
    Передаёт контакты за пределами дальности радара вашего корабля.
sandbox-weave-tooltip = { sandbox-cost }
    Уклоняется от ПРО на подходе, затем идёт по прямой на финальном участке.
sandbox-loiter-tooltip = { sandbox-cost }
    Кружит вокруг последней путевой точки или точки наведения без остановки таймера полёта.
sandbox-plot-tooltip = { sandbox-cost }
    До {$limit} путевых точек по порядку.
sandbox-undo-tooltip = Удаляет последнюю точку маршрута, даже если вы сдвигали предыдущую.
sandbox-center-tooltip = Центрирует экран на вашем корабле с сохранением масштаба.
sandbox-position-tooltip = Координаты курсора и дистанция от вашего корабля.
sandbox-mark-tooltip = Активные ГСН ищут цель возле этой точки, если цель не выбрана.
sandbox-tracks-tooltip = { sandbox-cost }
    Распределяет залп по максимальному числу целей с приоритетом первых выбранных.
    Последняя цель задаёт точку наведения. Если пусковые не выбраны, показывается план загрузки.
sandbox-any-tooltip = Фильтры фракций продолжают действовать.
sandbox-iff-cost = { sandbox-cost }
    Фильтры фракций применяются только к опознанным кораблям.
sandbox-launch-load-tooltip = Дополнительная нагрузка ЦП для пуска всех выбранных пусковых.
sandbox-upload-load-tooltip = Текущая нагрузка ЦП выбранных ракет и нагрузка после обновления плана.
sandbox-launch-tooltip = Строй: +{$cost} ЦП на ракету
    Ракеты обмениваются контактами и расходятся на подходе.
sandbox-group-tooltip = Выберите одну ракету, чтобы выделить всю её группу.
sandbox-retask-tooltip = Создаёт новую группу и начинает маршрут заново, но остановленные ракеты остаются на месте.
sandbox-hold-tooltip = Приостанавливает таймеры полёта без освобождения ЦП. Ракеты на финальном участке не останавливаются.
sandbox-resume-tooltip = Возобновляет текущий план с точки остановки каждой ракеты.
sandbox-attack-tooltip = Прерывает барражирование и направляет ракеты прямо на цель, даже если они остановлены.
sandbox-destroy-tooltip = Остановленные ракеты также подрываются.
sandbox-range-tooltip = Шаг колец дальности в метрах.
sandbox-extras = Строй: +{$formation} ЦП на ракету. ЛТЦ: +{$decoys} ЦП на каждую БВКМ или АТЛАНТ.
    При перегрузке новые группы летят по прямой, пока не освободится ЦП.
sandbox-no-servers = Нет подключённых серверов наведения «Песочницы».
sandbox-insufficient = Недостаточно мощности ЦП для этого плана.
sandbox-overload = Перегрузка ЦП! Новые группы теряют наведение.
sandbox-no-feed = Нет ЦП
sandbox-phase-Cruise = Марш
sandbox-phase-Route = Маршрут
sandbox-phase-Orbit = Барражирование
sandbox-phase-Terminal = Финальный
sandbox-phase-Weave = Манёвр
sandbox-phase-Hold = Стоп
sandbox-phase-Inertial = Инерция
sandbox-offline = Нет связи с системой управления огнём.
sandbox-no-tubes = Нет подключённых запитанных пусковых «Песочницы».
sandbox-lost = Цель потеряна.
sandbox-no-lock = Нет радарного захвата орудийной консоли.
sandbox-outside = Часть маршрута выходит за пределы дальности.
sandbox-launch-limits = Размер залпа выходит за лимиты целей.
sandbox-upload-limits = Размер группы выходит за лимиты целей.
sandbox-no-assignment = Невозможно распределить ракеты между выбранными целями.
