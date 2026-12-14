namespace Adm
{
    /// <summary>
    /// Клиентское меню АДМ на панели управления (кнопки ▶ ■ « » и цифровая клавиатура) — по инструкции для клиентов
    /// (внесение) и «Описанию сервисного режима АДМ MONIRON 6» (рис. 5, 58–62), ПНР («ТЕСТ СВЯЗИ»):
    ///   ГОТОВ К РАБОТЕ → ▶ → режим «ВНЕСЕНИЕ БАНКНОТ» (СТАРТ ▶ / ОТМЕНА ■ / ВЫБОР РЕЖИМА « ИЛИ »);
    ///   режимы листаются « и »: ВНЕСЕНИЕ БАНКНОТ, СЕРВИС, ИДЕНТИФИКАТОР АДМ, ТЕСТ СВЯЗИ; ■ — назад.
    /// Внесение: ▶ → «НОМИНАЛ / СУММА / ДЛЯ ЗАВЕРШЕНИЯ НАЖМИТЕ ■» → банкноты по одной → ■ → операция на терминале → чек.
    /// Пароль сервиса — последние шесть цифр С/Н АДМ (допускается инструкцией); 3 ошибки — блок до перезагрузки.
    /// </summary>
    public class ClientMenu
    {
        public enum Page { Ready, Deposit, Service, Ident, CommTest }
        public enum Sub { None, CashierAuth, Depositing, Printing, TakeReceipt, Password, PasswordLocked, CommTesting, CommDone, Cancelled }
        public int LastNote { get; private set; }

        public const string SerialNumber = "2600000151313";
        public const string Tid = "00317001";
        static readonly int[] Notes = { 100, 200, 500, 1000, 2000, 5000 };

        public Page Current { get; private set; } = Page.Ready;
        public Sub State { get; private set; } = Sub.None;
        public int Count { get; private set; }
        public int Sum { get; private set; }
        public int SessionTotal { get; private set; }
        float _timer;
        readonly char[] _pwd = "000000".ToCharArray();
        int _cursor;            // 0..5 — цифры, 6 — символ подтверждения
        int _wrong;
        readonly System.Random _rnd = new System.Random(7);

        public bool AwaitingCashier => State == Sub.CashierAuth;
        public bool Depositing => State == Sub.Depositing;

        public void Reset()
        {
            Current = Page.Ready; State = Sub.None; Count = 0; Sum = 0; LastNote = 0; _timer = 0;
            for (int i = 0; i < 6; i++) _pwd[i] = '0';
            _cursor = 0;
        }

        /// <summary>После перезагрузки по питанию блок пароля снимается (инструкция, п. 4.3).</summary>
        public void OnPowerCycle() { Reset(); _wrong = 0; }

        public void Tick(float dt)
        {
            if (_timer <= 0f) return;
            _timer -= dt;
            if (_timer > 0f) return;
            switch (State)
            {
                case Sub.CashierAuth: State = Sub.Cancelled; _timer = 2f; break;        // тайм-аут авторизации
                case Sub.Printing: State = Sub.TakeReceipt; _timer = 3f; break;
                case Sub.CommTesting: State = Sub.CommDone; _timer = 4f; break;
                case Sub.TakeReceipt: case Sub.CommDone: case Sub.Cancelled: State = Sub.None; Current = Page.Ready; break;
            }
        }

        /// <summary>Нажатие клавиши панели. key: play, stop, left, right, up, down, 0–9. Возвращает сообщение для журнала.</summary>
        public string Press(string key, AdmMachine m, bool startAllowed)
        {
            switch (State)
            {
                case Sub.CashierAuth:
                    if (key == "stop") { State = Sub.Cancelled; _timer = 2f; return "Внесение отменено"; }
                    return "Ожидание карты кассира и ПИН-кода на терминале";
                case Sub.Depositing:
                    if (key == "stop")
                    {
                        if (Count == 0) { State = Sub.Cancelled; _timer = 2f; return "Внесение отменено: банкнот нет"; }
                        State = Sub.Printing; _timer = 3f; SessionTotal += Sum;
                        return $"Внесение завершено: {Count} шт. на {Sum} руб. Операция на терминале, затем заберите чек";
                    }
                    return "Вносите банкноты по одной в купюроприёмник, завершение — ■";
                case Sub.Password: return PasswordKey(key, m);
                case Sub.PasswordLocked:
                    if (key == "stop") { State = Sub.None; Current = Page.Ready; }
                    return "Пароль заблокирован: перезагрузите АДМ по питанию и подождите 4 минуты";
                case Sub.Printing: case Sub.TakeReceipt: case Sub.CommTesting: case Sub.CommDone: case Sub.Cancelled:
                    return "Дождитесь окончания операции";
            }

            // выбор режима: « » листают режимы (1..4), ■ — на главный экран
            switch (key)
            {
                case "left": Current = Current <= Page.Deposit ? Page.CommTest : Current - 1; return "Режим: " + Title(Current);
                case "right": Current = Current == Page.CommTest ? Page.Deposit : Current + 1; return "Режим: " + Title(Current);
                case "stop": Current = Page.Ready; return "Отмена";
                case "play":
                    switch (Current)
                    {
                        case Page.Ready:
                            Current = Page.Deposit;
                            return "Режим «ВНЕСЕНИЕ БАНКНОТ». Для продолжения нажмите ▶";
                        case Page.Deposit:
                            if (!startAllowed) return "Внесение невозможно: АДМ не готова";
                            State = Sub.Depositing; Count = 0; Sum = 0; LastNote = 0;
                            return "АДМ в режиме приёма банкнот: вносите по одной, для завершения нажмите ■";
                        case Page.Service:
                            State = Sub.Password; _cursor = 0; for (int i = 0; i < 6; i++) _pwd[i] = '0';
                            return "Ввод пароля инженера (ключ № 1)";
                        case Page.CommTest:
                            State = Sub.CommTesting; _timer = 2.5f;
                            return "Тест связи с банком и мониторингом MONIRON MOST";
                        default: return "На этом экране ▶ не используется";
                    }
            }
            return "Клавиша на этом экране не используется";
        }

        string PasswordKey(string key, AdmMachine m)
        {
            if (key.Length == 1 && char.IsDigit(key[0]))
            {
                if (_cursor < 6) { _pwd[_cursor] = key[0]; _cursor = System.Math.Min(_cursor + 1, 6); }
                return "Цифра введена";
            }
            switch (key)
            {
                case "left": _cursor = (_cursor + 6) % 7; return "Позиция " + (_cursor + 1);
                case "right": _cursor = (_cursor + 1) % 7; return "Позиция " + (_cursor + 1);
                case "stop": State = Sub.None; Current = Page.Ready; return "Ввод пароля отменён";
                case "play":
                    if (_cursor < 6) { _pwd[_cursor] = (char)('0' + (_pwd[_cursor] - '0' + 1) % 10); return "Цифра " + _pwd[_cursor]; }
                    if (new string(_pwd) == SerialNumber.Substring(SerialNumber.Length - 6))
                    {
                        State = Sub.None; Current = Page.Ready; _wrong = 0;
                        return m.AuthServiceByPassword();
                    }
                    _wrong++;
                    if (_wrong >= 3) { State = Sub.PasswordLocked; return "Пароль неверный 3 раза — ввод заблокирован до перезагрузки"; }
                    _cursor = 0;
                    return $"Неверный пароль (попытка {_wrong} из 3)";
            }
            return "Клавиша не используется при вводе пароля";
        }

        public void InsertNote(out int note)
        {
            note = Notes[_rnd.Next(Notes.Length)];
            Count++; Sum += note; LastNote = note; _timer = 0f;
        }

        public void CashierAuthorized() { State = Sub.Depositing; _timer = 0f; }

        static string Title(Page p) => p == Page.Ready ? "ГОТОВ К РАБОТЕ" : p == Page.Deposit ? "ВНЕСЕНИЕ БАНКНОТ" : p == Page.Service ? "СЕРВИС" : p == Page.Ident ? "ИДЕНТИФИКАТОР АДМ" : "ТЕСТ СВЯЗИ";

        /// <summary>Строки 2–8 экрана (строка 1 — «EM» — заполняет прошивка).</summary>
        public void Fill(string[] l, AdmMachine m, string notReadyText)
        {
            switch (State)
            {
                case Sub.CashierAuth:
                    l[2] = "АВТОРИЗАЦИЯ"; l[3] = "ВСТАВЬТЕ КАРТУ"; l[4] = "В ТЕРМИНАЛ И"; l[5] = "ВВЕДИТЕ ПИН-КОД"; l[7] = "ОТМЕНА ■"; return;
                case Sub.Depositing:
                    // как в инструкции для клиентов: НОМИНАЛ / СУММА / ДЛЯ ЗАВЕРШЕНИЯ НАЖМИТЕ ■
                    l[2] = "НОМИНАЛ: " + (LastNote > 0 ? LastNote.ToString() : "***");
                    l[3] = "СУММА: " + (Sum > 0 ? Sum.ToString() : "***");
                    l[4] = "ДЛЯ ЗАВЕРШЕНИЯ"; l[5] = "НАЖМИТЕ ■"; return;
                case Sub.Printing:
                    l[2] = "СУММА: " + Sum; l[4] = "ОПЕРАЦИЯ"; l[5] = "НА ТЕРМИНАЛЕ..."; return;
                case Sub.TakeReceipt:
                    l[2] = "СУММА: " + Sum; l[4] = "ЗАБЕРИТЕ ЧЕК"; l[5] = "НА ТЕРМИНАЛЕ"; return;
                case Sub.Cancelled:
                    l[2] = "ОПЕРАЦИЯ ОТМЕНЕНА"; return;
                case Sub.Password:
                {
                    l[1] = "КЛЮЧ № 1";
                    l[2] = new string(_pwd) + "  OK";
                    l[3] = _cursor < 6 ? new string(' ', _cursor) + "_" : "        __";
                    l[5] = "ВЫБОР ВВОД ▶";
                    l[6] = "СМЕНА ПОЗИЦИИ « ИЛИ »";
                    return;
                }
                case Sub.PasswordLocked:
                    l[2] = "ПАРОЛЬ ЗАБЛОКИРОВАН"; l[3] = "ПЕРЕЗАГРУЗИТЕ АДМ"; return;
                case Sub.CommTesting:
                    l[2] = "ТЕСТ СВЯЗИ"; l[4] = "ПОДКЛЮЧЕНИЕ..."; return;
                case Sub.CommDone:
                {
                    bool net = m.LineOk("XP6");
                    l[2] = "ТЕСТ СВЯЗИ";
                    l[3] = net ? "БАНК: ОК" : "БАНК: НЕТ СВЯЗИ";
                    l[4] = net ? "МОНИТОРИНГ: ОК" : "МОНИТОРИНГ: НЕТ СВЯЗИ";
                    l[6] = "ЧЕК НАПЕЧАТАН";
                    return;
                }
            }
            switch (Current)
            {
                case Page.Ready:
                    l[2] = notReadyText ?? "ГОТОВ К РАБОТЕ"; l[4] = "СТАРТ ▶"; l[5] = "ДЛЯ ВЫБОРА: « ИЛИ »"; break;
                case Page.Deposit:
                    l[2] = "ВНЕСЕНИЕ БАНКНОТ"; l[4] = "СТАРТ ▶"; l[5] = "ОТМЕНА ■"; l[6] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
                case Page.Service:
                    l[2] = "СЕРВИС"; l[4] = "СТАРТ ▶"; l[5] = "ОТМЕНА ■"; l[6] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
                case Page.Ident:
                    l[1] = "ИДЕНТИФИКАТОР АДМ"; l[2] = "С/Н:"; l[3] = SerialNumber; l[4] = "ТИД:"; l[5] = Tid; l[7] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
                case Page.CommTest:
                    l[2] = "ТЕСТ СВЯЗИ"; l[4] = "СТАРТ ▶"; l[5] = "ОТМЕНА ■"; l[6] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
            }
        }
    }
}
