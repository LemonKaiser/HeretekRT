ent-CardBoxBlack = чёрная упаковка с колодой
    .desc = Картонная коробка для хранения вещей.
card-examined = Это { $target }.
cards-verb-shuffle = Перемешать
card-verb-shuffle-success = Карты перемешаны
cards-verb-draw = Вытянуть карту
cards-verb-flip = Перевернуть карты
card-verb-join = Положить в колоду
card-verb-organize-success =
    Карты перевёрнуты лицом { $facedown ->
        [true] вниз
       *[false] вверх
    }
cards-verb-organize-up = Перевернуть карты лицом вверх
cards-verb-organize-down = Перевернуть карты лицом вниз
cards-verb-pickcard = Выбрать карту
card-stack-examine =
    { $count ->
        [one] В этой стопке { $count } карт.
       *[other] Здесь { $count } карт в стопке.
    }
cards-stackquantitychange-added = Вы взяли карту (Всего карт: { $quantity })
cards-stackquantitychange-removed = Кто-то взял карту (Всего карт: { $quantity })
cards-stackquantitychange-joined = Вы объединили карты (Всего карт: { $quantity })
cards-stackquantitychange-split = Стопка разделена (Всего карт: { $quantity })
cards-stackquantitychange-unknown = Изменено количество стеков (Всего карт: { $quantity })
cards-verb-convert-to-deck = Сделать стопкой
cards-verb-split = Разделить пополам
