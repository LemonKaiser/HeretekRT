ore-silo-ui-itemlist-entry = { $linked ->
    [true] { "[Подключено] " }
   *[false] { "" }
    } { $name } ({ $beacon }) { $inRange ->
    [true] { "" }
   *[false] (Вне радиуса связи)
    }
