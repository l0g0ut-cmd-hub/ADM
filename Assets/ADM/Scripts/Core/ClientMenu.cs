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
        // Режимы клиентского меню (порядок листания « » — допущение тренажёра, состав — по словам заказчика 15.12.2026)
        public enum Page { Ready, Deposit, Collection, ReceiptCopy, ShiftCopy, DepositReport, CommTest, Service, Ident }
        const Page FirstMode = Page.Deposit, LastMode = Page.Ident;
        public enum Sub { None, CashierAuth, Depositing, Printing, TakeReceipt, Password, PasswordLocked, CommTesting, CommDone, Cancelled,
                          CollectorAuth, Reprint, NoData }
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
        public bool AwaitingCollector => State == Sub.CollectorAuth;
        /// <summary>На экране «ИДЕНТИФИКАТОР АДМ» справа выводится QR-код (С/Н АДМ).</summary>
        public bool ShowQr { get; private set; }
        public int LastDepositSum { get; private set; }
        public int LastDepositCount { get; private set; }
        public int SinceCollectionSum { get; private set; }
        public int SinceCollectionCount { get; private set; }
        string _printTitle = "";

        /// <summary>QR-код (версия 1, 21×21) с С/Н АДМ, построен tools/art (OpenCV QRCodeEncoder). 1 — тёмный модуль.</summary>
        public static readonly string[] Qr =
        {
            "111111101100101111111",
            "100000100100101000001",
            "101110101010101011101",
            "101110101001001011101",
            "101110101110001011101",
            "100000100000001000001",
            "111111101010101111111",
            "000000000110000000000",
            "111100101010010011101",
            "101100010000100100100",
            "001111100110111111011",
            "001101011110110000010",
            "110010110001010010100",
            "000000001100010001011",
            "111111100010011010000",
            "100000100101111100111",
            "101110100101001111001",
            "101110101100010011110",
            "101110101011010011000",
            "100000101111101001011",
            "111111101111100010110",
        };

        public void ClearQr() => ShowQr = false;
        public void CollectionDone() { SinceCollectionSum = 0; SinceCollectionCount = 0; }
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
                case Sub.Reprint: State = Sub.TakeReceipt; _timer = 3f; break;
                case Sub.CollectorAuth: State = Sub.Cancelled; _timer = 2f; break;
                case Sub.TakeReceipt: case Sub.CommDone: case Sub.Cancelled: case Sub.NoData: State = Sub.None; Current = Page.Ready; break;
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
                        LastDepositSum = Sum; LastDepositCount = Count; SinceCollectionSum += Sum; SinceCollectionCount += Count;
                        return $"Внесение завершено: {Count} шт. на {Sum} руб. Операция на терминале, затем заберите чек";
                    }
                    return "Вносите банкноты по одной в купюроприёмник, завершение — ■";
                case Sub.Password: return PasswordKey(key, m);
                case Sub.PasswordLocked:
                    if (key == "stop") { State = Sub.None; Current = Page.Ready; }
                    return "Пароль заблокирован: перезагрузите АДМ по питанию и подождите 4 минуты";
                case Sub.CollectorAuth:
                    if (key == "stop") { State = Sub.Cancelled; _timer = 2f; return "Инкассация отменена"; }
                    return "Ожидание карты инкассатора в терминале";
                case Sub.Printing: case Sub.TakeReceipt: case Sub.CommTesting: case Sub.CommDone: case Sub.Cancelled: case Sub.Reprint: case Sub.NoData:
                    return "Дождитесь окончания операции";
            }

            // выбор режима: « » листают режимы (1..4), ■ — на главный экран
            switch (key)
            {
                case "left": Current = Current <= FirstMode ? LastMode : Current - 1; return "Режим: " + Title(Current);
                case "right": Current = Current >= LastMode ? FirstMode : Current + 1; return "Режим: " + Title(Current);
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
                        case Page.Collection:
                            State = Sub.CollectorAuth; _timer = 60f;
                            return "Инкассация: инкассатор вставляет карту в терминал";
                        case Page.ReceiptCopy:
                            if (LastDepositCount == 0) { State = Sub.NoData; _timer = 2f; return "Повтор чека: операций нет"; }
                            State = Sub.Reprint; _timer = 2.5f; _printTitle = "ПОВТОР ЧЕКА";
                            return $"Повтор чека последнего внесения: {LastDepositSum} руб.";
                        case Page.ShiftCopy:
                            if (SessionTotal == 0) { State = Sub.NoData; _timer = 2f; return "Повтор чека смены: операций нет"; }
                            State = Sub.Reprint; _timer = 2.5f; _printTitle = "ПОВТОР ЧЕКА СМЕНЫ";
                            return $"Повтор чека смены: {SessionTotal} руб.";
                        case Page.DepositReport:
                            State = Sub.Reprint; _timer = 2.5f; _printTitle = "ПЕЧАТЬ ВНЕСЕНИЯ";
                            return $"Печать внесения с последней инкассации: {SinceCollectionCount} шт. на {SinceCollectionSum} руб.";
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

        static string Title(Page p)
        {
            switch (p)
            {
                case Page.Ready: return "ГОТОВ К РАБОТЕ";
                case Page.Deposit: return "ВНЕСЕНИЕ БАНКНОТ";
                case Page.Collection: return "ИНКАССАЦИЯ СЕЙФА АДМ";
                case Page.ReceiptCopy: return "ПОВТОР ЧЕКА";
                case Page.ShiftCopy: return "ПОВТОР ЧЕКА СМЕНЫ";
                case Page.DepositReport: return "ПЕЧАТЬ ВНЕСЕНИЯ";
                case Page.CommTest: return "ТЕСТ СВЯЗИ";
                case Page.Service: return "СЕРВИС";
                default: return "ИДЕНТИФИКАТОР АДМ";
            }
        }

        /// <summary>Строки 2–8 экрана (строка 1 — «EM» — заполняет прошивка).</summary>
        public void Fill(string[] l, AdmMachine m, string notReadyText)
        {
            ShowQr = false;
            switch (State)
            {
                case Sub.CollectorAuth:
                    l[2] = "ИНКАССАЦИЯ"; l[3] = "ВСТАВЬТЕ КАРТУ"; l[4] = "ИНКАССАТОРА"; l[5] = "В ТЕРМИНАЛ"; l[7] = "ОТМЕНА ■"; return;
                case Sub.Reprint:
                    l[2] = _printTitle; l[4] = "ПЕЧАТЬ ЧЕКА..."; return;
                case Sub.NoData:
                    l[2] = Title(Current); l[4] = "НЕТ ОПЕРАЦИЙ"; return;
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
                    // слева С/Н и ТИД, справа QR-код (рисует LcdRenderer по Qr)
                    l[1] = "ИДЕНТИФИКАТОР"; l[2] = "С/Н:"; l[3] = SerialNumber; l[4] = "ТИД:"; l[5] = Tid; l[7] = "« ИЛИ »";
                    ShowQr = true; break;
                case Page.Collection: case Page.ReceiptCopy: case Page.ShiftCopy: case Page.DepositReport:
                    l[2] = Title(Current); l[4] = "СТАРТ ▶"; l[5] = "ОТМЕНА ■"; l[6] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
                case Page.CommTest:
                    l[2] = "ТЕСТ СВЯЗИ"; l[4] = "СТАРТ ▶"; l[5] = "ОТМЕНА ■"; l[6] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
            }
        }
    }
}
