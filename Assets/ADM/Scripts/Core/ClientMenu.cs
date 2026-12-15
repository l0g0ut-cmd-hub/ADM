namespace Adm
{
    /// <summary>
    /// Клиентское меню АДМ на панели управления (кнопки ▶ ■ « » и цифровая клавиатура). Источники:
    ///  • «Краткая инструкция для кассира» — экраны ГОТОВ К РАБОТЕ, ВНЕСЕНИЕ БАНКНОТ, НОМИНАЛ/СУММА, ПОВТОР ЧЕКА,
    ///    ПЕЧАТЬ ВНЕСЕНИЯ, ПОВТОР ЧЕКА СМЕНЫ, ТЕСТ СВЯЗИ, ПЕРЕЗАГРУЗКА, ЗАКРЫТИЕ СМЕНЫ, ОПЕРАЦИЯ НЕ ЗАВЕРШЕНА,
    ///    ЗАКРОЙТЕ БЛОК ПРИЕМА!;
    ///  • «Руководство … в режиме инкассации», п. 5.2–5.11 (вариант Б) — ИНКАССАЦИЯ СЕЙФА → ВСТАВЬТЕ КАРТУ →
    ///    ИНКАССАТОР ПОДТВЕРЖДЕН / РАЗБЛОКИРОВКА ЗАМКА → … / ОТКР. ЗАМОК СЕЙФА → смена мешка → ■ → «Сверка итогов»;
    ///  • «Описание сервисного режима» (рис. 5, 58–62) — СЕРВИС (пароль), ИДЕНТИФИКАТОР АДМ.
    /// Раскладка строк — как на рис. 2 руководства инкассатора: 1 — версия/EM, 2 — режим, 4 — СТАРТ ▶, 5 — ОТМЕНА ■,
    /// 6 — ВЫБОР РЕЖИМА: « ИЛИ ». Порядок листания режимов в документах не приведён — допущение тренажёра.
    /// </summary>
    public class ClientMenu
    {
        public enum Page
        {
            Ready, Deposit, Collection, ReceiptCopy, DepositReport, ShiftCopy, ShiftClose, CommTest, Reboot, Service, Ident
        }
        const Page FirstMode = Page.Deposit, LastMode = Page.Ident;

        public enum Sub
        {
            None, CashierAuth, Depositing, Printing, TakeReceipt, Password, PasswordLocked, CommTesting, CommDone, Cancelled,
            CollectorAuth, CollectorUnlocking, CollectorOpen, NoData, Rebooting
        }

        public const string SerialNumber = "2600000151313";
        public const string Tid = "00317001";
        static readonly int[] Notes = { 100, 200, 500, 1000, 2000, 5000 };

        public Page Current { get; private set; } = Page.Ready;
        public Sub State { get; private set; } = Sub.None;
        public int Count { get; private set; }
        public int Sum { get; private set; }
        public int LastNote { get; private set; }
        public int SessionTotal { get; private set; }      // внесено за текущую «виртуальную смену»
        public int LastShiftTotal { get; private set; }    // итог последней закрытой смены (для «Повтор чека смены»)
        public int LastDepositSum { get; private set; }
        public int LastDepositCount { get; private set; }
        public int SinceCollectionSum { get; private set; }
        public int SinceCollectionCount { get; private set; }
        /// <summary>Внесение прервано (питание, ошибка, выдвинут купюроприёмник) — «ОПЕРАЦИЯ НЕ ЗАВЕРШЕНА».</summary>
        public bool Unfinished { get; private set; }
        /// <summary>Инкассация идёт через меню — завершается кнопкой ■ после закрытия двери (п. 5.11).</summary>
        public bool CollectionViaMenu => State == Sub.CollectorUnlocking || State == Sub.CollectorOpen;
        public bool AwaitingCashier => State == Sub.CashierAuth;
        public bool AwaitingCollector => State == Sub.CollectorAuth;
        /// <summary>Пока на экране «РАЗБЛОКИРОВКА ЗАМКА», вводить ПИН на замке нельзя (п. 5.6).</summary>
        public bool LockStillBlocked => State == Sub.CollectorUnlocking;
        public bool Depositing => State == Sub.Depositing;
        /// <summary>На экране «ИДЕНТИФИКАТОР АДМ» справа выводится QR-код (С/Н АДМ).</summary>
        public bool ShowQr { get; private set; }

        /// <summary>QR-код (версия 1, 21×21) с С/Н АДМ, построен OpenCV QRCodeEncoder. 1 — тёмный модуль.</summary>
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

        float _timer;
        string _printTitle = "", _printLine = "";
        Page _afterPrint = Page.Ready;
        readonly char[] _pwd = "000000".ToCharArray();
        int _cursor;            // 0..5 — цифры, 6 — символ подтверждения
        int _wrong;
        readonly System.Random _rnd = new System.Random(7);

        public void ClearQr() => ShowQr = false;
        public void CollectionDone() { SinceCollectionSum = 0; SinceCollectionCount = 0; }

        public void Reset()
        {
            if (State == Sub.Depositing && Count > 0) Unfinished = true;   // деньги в сейфе, а чека нет
            Current = Page.Ready; State = Sub.None; _timer = 0;
            if (!Unfinished) { Count = 0; Sum = 0; LastNote = 0; }
            for (int i = 0; i < 6; i++) _pwd[i] = '0';
            _cursor = 0;
        }

        /// <summary>Начало сценария: исправная АДМ без истории операций.</summary>
        public void HardReset()
        {
            State = Sub.None; Unfinished = false; Count = 0; Sum = 0; LastNote = 0; SessionTotal = 0; LastShiftTotal = 0;
            LastDepositSum = 0; LastDepositCount = 0; SinceCollectionSum = 0; SinceCollectionCount = 0; _wrong = 0;
            Reset();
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
                case Sub.CashierAuth: case Sub.CollectorAuth: State = Sub.Cancelled; _timer = 2f; break;   // тайм-аут карты
                case Sub.CollectorUnlocking: State = Sub.CollectorOpen; break;  // предчек напечатан, карту забрали
                case Sub.Printing: State = Sub.TakeReceipt; _timer = 3f; break;
                case Sub.CommTesting: State = Sub.CommDone; _timer = 4f; break;
                case Sub.TakeReceipt: case Sub.CommDone: case Sub.Cancelled: case Sub.NoData:
                    State = Sub.None; Current = _afterPrint; _afterPrint = Page.Ready; break;
            }
        }

        void Print(string title, string line, float seconds = 3f)
        {
            State = Sub.Printing; _printTitle = title; _printLine = line; _timer = seconds;
        }

        /// <summary>Нажатие клавиши панели. key: play, stop, left, right, up, down, 0–9. Возвращает сообщение для журнала.</summary>
        public string Press(string key, AdmMachine m, bool startAllowed)
        {
            switch (State)
            {
                case Sub.CashierAuth:
                case Sub.CollectorAuth:
                    if (key == "stop") { State = Sub.Cancelled; _timer = 2f; return "Операция отменена"; }
                    return State == Sub.CollectorAuth ? "Вставьте карту инкассатора в терминал и введите ПИН-код"
                                                      : "Следуйте командам на терминале";
                case Sub.Depositing:
                    if (key == "stop")
                    {
                        if (Count == 0) { State = Sub.Cancelled; _timer = 2f; return "Внесение отменено: банкнот нет"; }
                        return FinishDeposit();
                    }
                    return "Вносите банкноты по одной в купюроприёмник, завершение — ■";
                case Sub.CollectorUnlocking:
                    return "Идёт разблокировка замка: ПИН на замке сейфа пока не вводить";
                case Sub.CollectorOpen:
                    if (key != "stop") return "Откройте сейф кодом, смените мешок, закройте дверь и нажмите ■";
                    if (!m.SafeClosedAndLocked) return "Сначала закройте дверь сейфа и поверните ручку замка";
                    m.FinishCollection();
                    CollectionDone();
                    Print("ИНКАССАЦИЯ", "СВЕРКА ИТОГОВ", 3f);
                    return "Инкассация завершена: терминал печатает чек «Сверка итогов». Заберите карту";
                case Sub.Password: return PasswordKey(key, m);
                case Sub.PasswordLocked:
                    if (key == "stop") { State = Sub.None; Current = Page.Ready; }
                    return "Пароль заблокирован: перезагрузите АДМ по питанию и подождите 4 минуты";
                case Sub.None: break;
                default: return "Дождитесь окончания операции";
            }

            // Незавершённое внесение: ▶ — довести операцию на терминале и напечатать чек
            if (Unfinished && Current == Page.Ready && key == "play")
            {
                Unfinished = false;
                return FinishDeposit();
            }

            switch (key)
            {
                case "left": Current = Current <= FirstMode ? LastMode : Current - 1; return "Режим: " + Title(Current);
                case "right": Current = Current >= LastMode || Current == Page.Ready ? FirstMode : Current + 1; return "Режим: " + Title(Current);
                case "stop": Current = Page.Ready; return "Отмена, главный экран";
                case "play": return Start(m, startAllowed);
            }
            return "Клавиша на этом экране не используется";
        }

        string Start(AdmMachine m, bool startAllowed)
        {
            switch (Current)
            {
                case Page.Ready:
                    Current = Page.Deposit;
                    return "Режим «ВНЕСЕНИЕ БАНКНОТ». Для начала внесения нажмите ▶";
                case Page.Deposit:
                    if (!startAllowed) return "Внесение невозможно: терминал не готов";
                    State = Sub.Depositing; Count = 0; Sum = 0; LastNote = 0;
                    return "Следуйте командам на терминале. Вносите банкноты по одной, для завершения нажмите ■";
                case Page.Collection:
                    State = Sub.CollectorAuth; _timer = 90f;
                    return "Инкассация: вставьте карту инкассатора в терминал и введите ПИН-код";
                case Page.ReceiptCopy:
                    if (LastDepositCount == 0) return NoData();
                    _afterPrint = Page.ReceiptCopy;
                    Print("ПОВТОР ЧЕКА", "СУММА: " + LastDepositSum);
                    return $"Дубликат чека внесения: {LastDepositSum} руб.";
                case Page.DepositReport:
                    if (LastDepositCount == 0) return NoData();
                    _afterPrint = Page.DepositReport;
                    Print("ПЕЧАТЬ ВНЕСЕНИЯ", $"{LastDepositCount} ШТ. {LastDepositSum} РУБ.");
                    return $"Дубликат последнего чека АДМ с разбивкой по номиналам: {LastDepositCount} шт. на {LastDepositSum} руб.";
                case Page.ShiftCopy:
                    _afterPrint = Page.ShiftCopy;
                    Print("ПОВТОР ЧЕКА СМЕНЫ", "СУММА: " + LastShiftTotal);
                    return $"Дубликат чека открытия/закрытия виртуальной смены: {LastShiftTotal} руб.";
                case Page.ShiftClose:
                    LastShiftTotal = SessionTotal; SessionTotal = 0;
                    Print("ЗАКРЫТИЕ СМЕНЫ", "СУММА: " + LastShiftTotal);
                    return $"Виртуальная смена закрыта, чек: {LastShiftTotal} руб.";
                case Page.CommTest:
                    State = Sub.CommTesting; _timer = 2.5f; _afterPrint = Page.CommTest;
                    return "Тест связи: результат будет напечатан на терминале";
                case Page.Reboot:
                    State = Sub.None; Current = Page.Ready;
                    return m.RebootFromMenu();
                case Page.Service:
                    State = Sub.Password; _cursor = 0; for (int i = 0; i < 6; i++) _pwd[i] = '0';
                    return "Ввод пароля инженера (ключ № 1)";
                default: return "На этом экране ▶ не используется";
            }
        }

        string NoData() { State = Sub.NoData; _timer = 2f; _afterPrint = Current; return Title(Current) + ": операций нет"; }

        string FinishDeposit()
        {
            SessionTotal += Sum; LastDepositSum = Sum; LastDepositCount = Count;
            SinceCollectionSum += Sum; SinceCollectionCount += Count;
            Print("ВНЕСЕНИЕ", "СУММА: " + Sum);
            return $"Внесение завершено: {Count} шт. на {Sum} руб. Следуйте командам на терминале, заберите чек";
        }

        /// <summary>Терминал принял карту инкассатора и ПИН (п. 5.5–5.6).</summary>
        public void CollectorConfirmed() { State = Sub.CollectorUnlocking; _timer = 4f; }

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
                case Page.Collection: return "ИНКАССАЦИЯ СЕЙФА";
                case Page.ReceiptCopy: return "ПОВТОР ЧЕКА";
                case Page.DepositReport: return "ПЕЧАТЬ ВНЕСЕНИЯ";
                case Page.ShiftCopy: return "ПОВТОР ЧЕКА СМЕНЫ";
                case Page.ShiftClose: return "ЗАКРЫТИЕ СМЕНЫ";
                case Page.CommTest: return "ТЕСТ СВЯЗИ";
                case Page.Reboot: return "ПЕРЕЗАГРУЗКА";
                case Page.Service: return "СЕРВИС";
                default: return "ИДЕНТИФИКАТОР АДМ";
            }
        }

        /// <summary>Экраны инкассации (режим прошивки «Инкассация»).</summary>
        public bool FillCollection(string[] l)
        {
            switch (State)
            {
                case Sub.CollectorUnlocking: l[1] = "ИНКАССАТОР"; l[2] = "ПОДТВЕРЖДЕН"; l[3] = "РАЗБЛОКИРОВКА ЗАМКА"; return true;
                case Sub.CollectorOpen: l[1] = "ИНКАССАТОР"; l[2] = "ПОДТВЕРЖДЕН"; l[3] = "ОТКР. ЗАМОК СЕЙФА"; return true;
            }
            return false;
        }

        /// <summary>Строки 2–8 экрана (строка 1 — версия/«EM» — заполняет прошивка).</summary>
        public void Fill(string[] l, AdmMachine m, string notReadyText)
        {
            ShowQr = false;
            switch (State)
            {
                case Sub.CollectorAuth:
                    l[1] = "ВСТАВЬТЕ КАРТУ"; l[4] = "ОТМЕНА ■"; return;
                case Sub.CashierAuth:
                    l[1] = "СЛЕДУЙТЕ КОМАНДАМ"; l[2] = "НА ТЕРМИНАЛЕ"; l[4] = "ОТМЕНА ■"; return;
                case Sub.NoData:
                    l[1] = Title(Current); l[3] = "НЕТ ОПЕРАЦИЙ"; return;
                case Sub.Depositing:
                    // как в инструкции для кассира: НОМИНАЛ / СУММА / ДЛЯ ЗАВЕРШЕНИЯ / НАЖМИТЕ ■
                    l[1] = "НОМИНАЛ: " + (LastNote > 0 ? LastNote.ToString() : "***");
                    l[2] = "СУММА: " + (Sum > 0 ? Sum.ToString() : "***");
                    l[3] = "ДЛЯ ЗАВЕРШЕНИЯ"; l[4] = "НАЖМИТЕ ■"; return;
                case Sub.Printing:
                    l[1] = _printTitle; l[2] = _printLine; l[4] = "СЛЕДУЙТЕ КОМАНДАМ"; l[5] = "НА ТЕРМИНАЛЕ"; return;
                case Sub.TakeReceipt:
                    l[1] = _printTitle; l[2] = _printLine; l[4] = "ЗАБЕРИТЕ ЧЕК"; return;
                case Sub.Cancelled:
                    l[1] = "ОПЕРАЦИЯ ОТМЕНЕНА"; return;
                case Sub.Password:
                    l[1] = "КЛЮЧ № 1";
                    l[2] = new string(_pwd) + "  OK";
                    l[3] = _cursor < 6 ? new string(' ', _cursor) + "_" : "        __";
                    l[5] = "ВЫБОР ВВОД ▶";
                    l[6] = "СМЕНА ПОЗИЦИИ « ИЛИ »";
                    return;
                case Sub.PasswordLocked:
                    l[1] = "ПАРОЛЬ ЗАБЛОКИРОВАН"; l[2] = "ПЕРЕЗАГРУЗИТЕ АДМ"; return;
                case Sub.CommTesting:
                    l[1] = "ТЕСТ СВЯЗИ"; l[3] = "ПРОВЕРКА..."; return;
                case Sub.CommDone:
                    // результат печатается на терминале: «Проверка связи — Успешно / Ошибка»
                    l[1] = "ТЕСТ СВЯЗИ"; l[3] = m.LineOk("XP6") ? "УСПЕШНО" : "ОШИБКА"; l[4] = "ЗАБЕРИТЕ ЧЕК"; return;
            }
            switch (Current)
            {
                case Page.Ready:
                    if (Unfinished && notReadyText == null)
                    {
                        l[1] = "ОПЕРАЦИЯ НЕ ЗАВЕРШЕНА"; l[3] = "СТАРТ ▶"; l[5] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
                    }
                    l[1] = notReadyText ?? "ГОТОВ К РАБОТЕ"; l[3] = "СТАРТ ▶"; l[5] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
                case Page.Ident:
                    // слева С/Н и ТИД, справа QR-код (рисует LcdRenderer по Qr); текст слева — не шире 13 знаков
                    l[1] = "ИДЕНТИФИКАТОР"; l[2] = "С/Н:"; l[3] = SerialNumber; l[4] = "ТИД:"; l[5] = Tid; l[7] = "« ИЛИ »";
                    ShowQr = true; break;
                default:
                    l[1] = Title(Current); l[3] = "СТАРТ ▶"; l[4] = "ОТМЕНА ■"; l[5] = "ВЫБОР РЕЖИМА: « ИЛИ »"; break;
            }
        }
    }
}
