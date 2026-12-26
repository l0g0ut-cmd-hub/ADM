namespace Adm
{
    /// <summary>
    /// Клиентское меню АДМ на панели управления (кнопки ▶ ■ « » и цифровая клавиатура). Источники:
    ///  • «Краткая инструкция для кассира» — экраны ГОТОВ К РАБОТЕ, ВНЕСЕНИЕ БАНКНОТ, НОМИНАЛ/СУММА, ПОВТОР ЧЕКА,
    ///    ПЕЧАТЬ ВНЕСЕНИЯ, ПОВТОР ЧЕКА СМЕНЫ, ТЕСТ СВЯЗИ, ПЕРЕЗАГРУЗКА, ЗАКРЫТИЕ СМЕНЫ, ОПЕРАЦИЯ НЕ ЗАВЕРШЕНА,
    ///    ЗАКРОЙТЕ БЛОК ПРИЕМА!;
    ///  • «Руководство … в режиме инкассации», п. 5.2–5.11 (вариант Б) — ИНКАССАЦИЯ СЕЙФА → ВСТАВЬТЕ КАРТУ →
    ///    ИНКАССАТОР ПОДТВЕРЖДЕН / РАЗБЛОКИРОВКА ЗАМКА → … / ОТКР. ЗАМОК СЕЙФА → смена мешка → ■ → «Сверка итогов»;
    ///  • «Описание сервисного режима» (рис. 5, 58–62) — СЕРВИС (пароль), ИДЕНТИФИКАТОР АДМ;
    ///  • видео заказчика (реальная АДМ v5, ПО 33.103.140) — порядок экранов, раскладка строк, «ЗАЯВКА В СЕРВИС», номера чеков/смен.
    /// </summary>
    public class ClientMenu
    {
        // Порядок — как на видео с реальной АДМ v5 (ПО 33.103.140): главный экран входит в круг листания « ».
        public enum Page
        {
            Ready, Deposit, Collection, Service, ReceiptCopy, CommTest, ShiftClose, ShiftCopy, Reboot, DepositReport, ServiceRequest, Ident
        }
        const Page LastPage = Page.Ident;

        public enum Sub
        {
            None, CashierAuth, Depositing, Printing, TakeReceipt, Password, PasswordLocked, CommTesting, CommDone, Cancelled,
            CollectorAuth, CollectorUnlocking, CollectorOpen, NoData, Rebooting, EngineerAuth
        }

        public const string SerialNumber = "2600000123456"; // учебный номер, как в примере инструкции MAI; настоящих С/Н в программе нет
        /// <summary>Пароль клиентского меню — последние 6 цифр С/Н, как на реальной АДМ.</summary>
        public const string MenuPassword = "123456";
        public const string Tid = "46000123"; // учебный ТИД, он же на чеках терминала; полностью в ГПБ — 12 цифр с нулями впереди (000046000123)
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
        public bool AwaitingEngineer => State == Sub.EngineerAuth;
        /// <summary>Пока на экране «РАЗБЛОКИРОВКА ЗАМКА», вводить ПИН на замке нельзя (п. 5.6).</summary>
        public bool LockStillBlocked => State == Sub.CollectorUnlocking;
        public bool Depositing => State == Sub.Depositing;
        /// <summary>QR-код справа на экране («ИДЕНТИФИКАТОР АДМ», «ЗАЯВКА В СЕРВИС»), иначе null.</summary>
        public string[] QrRows { get; private set; }
        public bool ShowQr => QrRows != null;
        // Номера чеков и смен — как на видео с реальной АДМ («ПОВТОР ЧЕКА:125», «ЗАКРЫТИЕ СМЕНЫ:3», «ПОВТОР ЧЕКА СМЕНЫ:2»)
        public int ReceiptNo { get; private set; } = 125;
        public int ShiftNo { get; private set; } = 3;

        /// <summary>QR-коды экранов «ИДЕНТИФИКАТОР АДМ» и «ЗАЯВКА В СЕРВИС» (версия 6, 41 модуль + поле 2 = 45×45, уровень H — плотность как на видео
        /// с реальной АДМ; 1 модуль = 1 точка ЖК). Содержимое реальных кодов с видео не читается — здесь допущение:
        /// оба ведут на https://t.me/H3llFir3 (по указанию заказчика). 1 — тёмный модуль.</summary>
        public static readonly string[] QrIdent =
        {
            "000000000000000000000000000000000000000000000",
            "000000000000000000000000000000000000000000000",
            "001111111000111010001111011000001100111111100",
            "001000001011001111111011011000101010100000100",
            "001011101001000101100110001101111110101110100",
            "001011101000110000010110011011110110101110100",
            "001011101001101111000101111110100110101110100",
            "001000001010100100000101110001000100100000100",
            "001111111010101010101010101010101010111111100",
            "000000000010000100001011011100010000000000000",
            "000000111100100010010100000111011100110001000",
            "000100010101001111101000110000111000010101000",
            "001000111101100010110101000101001011111001100",
            "001110000001101000101101110110000110101100100",
            "001100101100111001011000101101100010010000000",
            "001011000110011011111111010010001101011000000",
            "000010101101011110110001111001010101100000000",
            "000001100110111100000110000001111110011101000",
            "000110011101110011000110111010001000010101100",
            "000010100011110101101100011100110111111110100",
            "001011101101110010110000010100101011110100100",
            "001101010100100111000110010000000001010000000",
            "000101001110100001101001010001100110001010000",
            "000001000100100010110010000100011101110000100",
            "000010101000010000111101011101001101111010100",
            "000010010101110110010001010001110110101110100",
            "001110011110101000011110100010010010011111000",
            "000011110001101000110000101001001011001010000",
            "001000101001011010111011110011010010000000000",
            "001001100010100010110011010101011111010101000",
            "001110001011010111010100100010001001100001100",
            "001100000110000111110000001010110110011001000",
            "000011111010011100100001110100101011011001100",
            "000010110010000101101100110110000001000100100",
            "001111111000010001110110000011100111111110000",
            "000000000011101011100000110010001110001001100",
            "001111111010010100001001000101010010101011100",
            "001000001011010101000000110011111110001111100",
            "001011101010101101110011110100001011111110100",
            "001011101001001100001011011010110100010111000",
            "001011101000101101011011000000111111000101100",
            "001000001001100010110110110100011001110001100",
            "001111111001001001011110101101010111111011000",
            "000000000000000000000000000000000000000000000",
            "000000000000000000000000000000000000000000000"
        };
        public static readonly string[] QrRequest =
        {
            "000000000000000000000000000000000000000000000",
            "000000000000000000000000000000000000000000000",
            "001111111000111010001111011000001100111111100",
            "001000001011001111111011011000101010100000100",
            "001011101001000101100110001101111110101110100",
            "001011101000110000010110011011110110101110100",
            "001011101001101111000101111110100110101110100",
            "001000001010100100000101110001000100100000100",
            "001111111010101010101010101010101010111111100",
            "000000000010000100001011011100010000000000000",
            "000000111100100010010100000111011100110001000",
            "000100010101001111101000110000111000010101000",
            "001000111101100010110101000101001011111001100",
            "001110000001101000101101110110000110101100100",
            "001100101100111001011000101101100010010000000",
            "001011000110011011111111010010001101011000000",
            "000010101101011110110001111001010101100000000",
            "000001100110111100000110000001111110011101000",
            "000110011101110011000110111010001000010101100",
            "000010100011110101101100011100110111111110100",
            "001011101101110010110000010100101011110100100",
            "001101010100100111000110010000000001010000000",
            "000101001110100001101001010001100110001010000",
            "000001000100100010110010000100011101110000100",
            "000010101000010000111101011101001101111010100",
            "000010010101110110010001010001110110101110100",
            "001110011110101000011110100010010010011111000",
            "000011110001101000110000101001001011001010000",
            "001000101001011010111011110011010010000000000",
            "001001100010100010110011010101011111010101000",
            "001110001011010111010100100010001001100001100",
            "001100000110000111110000001010110110011001000",
            "000011111010011100100001110100101011011001100",
            "000010110010000101101100110110000001000100100",
            "001111111000010001110110000011100111111110000",
            "000000000011101011100000110010001110001001100",
            "001111111010010100001001000101010010101011100",
            "001000001011010101000000110011111110001111100",
            "001011101010101101110011110100001011111110100",
            "001011101001001100001011011010110100010111000",
            "001011101000101101011011000000111111000101100",
            "001000001001100010110110110100011001110001100",
            "001111111001001001011110101101010111111011000",
            "000000000000000000000000000000000000000000000",
            "000000000000000000000000000000000000000000000"
        };

        float _timer;
        string _printTitle = "", _printLine = "";
        Page _afterPrint = Page.Ready;
        readonly char[] _pwd = "000000".ToCharArray();
        int _cursor;            // 0..5 — цифры, 6 — символ подтверждения
        int _wrong;
        readonly System.Random _rnd = new System.Random(7);

        public void ClearQr() => QrRows = null;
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
            ReceiptNo = 125; ShiftNo = 3;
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
                case Sub.CashierAuth: case Sub.CollectorAuth: case Sub.EngineerAuth: State = Sub.Cancelled; _timer = 2f; break;   // тайм-аут карты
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
                case Sub.EngineerAuth:
                    if (key == "stop") { State = Sub.Cancelled; _timer = 2f; return "Операция отменена"; }
                    if (State == Sub.EngineerAuth) return "Терминал просит карту инженера: вставьте карту и введите ПИН-код";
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
                case "left": Current = Current == Page.Ready ? LastPage : Current - 1; return "Экран: " + Title(Current);
                case "right": Current = Current == LastPage ? Page.Ready : Current + 1; return "Экран: " + Title(Current);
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
                    _afterPrint = Page.ReceiptCopy;
                    Print("ПОВТОР ЧЕКА:" + ReceiptNo, LastDepositCount > 0 ? "СУММА: " + LastDepositSum : "");
                    return $"Дубликат чека внесения № {ReceiptNo}";
                case Page.DepositReport:
                    if (LastDepositCount == 0) return NoData();
                    _afterPrint = Page.DepositReport;
                    Print("ПЕЧАТЬ ВНЕСЕНИЯ", $"{LastDepositCount} ШТ. {LastDepositSum} РУБ.");
                    return $"Дубликат последнего чека АДМ с разбивкой по номиналам: {LastDepositCount} шт. на {LastDepositSum} руб.";
                case Page.ShiftCopy:
                    _afterPrint = Page.ShiftCopy;
                    Print("ПОВТОР ЧЕКА СМЕНЫ:" + (ShiftNo - 1), "");
                    return $"Дубликат чека закрытия виртуальной смены № {ShiftNo - 1}";
                case Page.ShiftClose:
                {
                    int closed = ShiftNo;
                    LastShiftTotal = SessionTotal; SessionTotal = 0; ShiftNo++;
                    Print("ЗАКРЫТИЕ СМЕНЫ:" + closed, "СУММА: " + LastShiftTotal);
                    return $"Виртуальная смена № {closed} закрыта, чек: {LastShiftTotal} руб.";
                }
                case Page.CommTest:
                    State = Sub.CommTesting; _timer = 2.5f; _afterPrint = Page.CommTest;
                    return "Тест связи: результат будет напечатан на терминале";
                case Page.Reboot:
                    State = Sub.None; Current = Page.Ready;
                    return m.RebootFromMenu();
                case Page.Service:
                {   // с терминалом вход по карте инженера и ПИН (заказчик, 26.12); без терминала — паролем
                    var tm = m.Get(AdmMachine.TerminalId);
                    if (tm != null && tm.Installed && tm.Condition != ComponentCondition.Damaged) { State = Sub.EngineerAuth; _timer = 90f; return "Терминал просит карту инженера: вставьте карту и введите ПИН-код"; }
                }
                    State = Sub.Password; _cursor = 0; for (int i = 0; i < 6; i++) _pwd[i] = '0';
                    return "Ввод пароля инженера (ключ № 1)";
                default: return "На этом экране ▶ не используется";
            }
        }

        string NoData() { State = Sub.NoData; _timer = 2f; _afterPrint = Current; return Title(Current) + ": операций нет"; }

        string FinishDeposit()
        {
            SessionTotal += Sum; LastDepositSum = Sum; LastDepositCount = Count; ReceiptNo++;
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
                    if (new string(_pwd) == MenuPassword)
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
            note = PnrMode.Active ? 500 : Notes[_rnd.Next(Notes.Length)];   // в режиме ПНР вносят учебную 500
            Count++; Sum += note; LastNote = note; _timer = 0f;
        }

        public void CashierAuthorized() { State = Sub.Depositing; _timer = 0f; }

        string Title(Page p)
        {
            switch (p)
            {
                case Page.Ready: return "ГОТОВ К РАБОТЕ";
                case Page.Deposit: return "ВНЕСЕНИЕ БАНКНОТ";
                case Page.Collection: return "ИНКАССАЦИЯ СЕЙФА АДМ";
                case Page.ReceiptCopy: return "ПОВТОР ЧЕКА:" + ReceiptNo;
                case Page.DepositReport: return "ПЕЧАТЬ ВНЕСЕНИЯ";
                case Page.ShiftCopy: return "ПОВТОР ЧЕКА СМЕНЫ:" + (ShiftNo - 1);
                case Page.ShiftClose: return "ЗАКРЫТИЕ СМЕНЫ:" + ShiftNo;
                case Page.ServiceRequest: return "ЗАЯВКА В СЕРВИС";
                case Page.CommTest: return "ТЕСТ СВЯЗИ";
                case Page.Reboot: return "ПЕРЕЗАГРУЗКА";
                case Page.Service: return "СЕРВИС";
                default: return "ИДЕНТИФИКАТОР АДМ";
            }
        }

        /// <summary>Экраны инкассации (режим прошивки «Инкассация», п. 5.6–5.7).</summary>
        public bool FillCollection(string[] l)
        {
            switch (State)
            {
                case Sub.CollectorUnlocking: l[2] = "ИНКАССАТОР"; l[3] = "ПОДТВЕРЖДЕН"; l[4] = "РАЗБЛОКИРОВКА ЗАМКА"; return true;
                case Sub.CollectorOpen: l[2] = "ИНКАССАТОР"; l[3] = "ПОДТВЕРЖДЕН"; l[4] = "ОТКР. ЗАМОК СЕЙФА"; return true;
            }
            return false;
        }

        const string Choose = "ДЛЯ ВЫБОРА: « ИЛИ »";

        /// <summary>
        /// Строки экрана по видео с реальной АДМ: 0 — «EM» справа (в новом ПО 33.103.2xx версия — только на «СЕРВИС»), 2 — заголовок,
        /// 5 — «СТАРТ ▶», 6 — «ОТМЕНА ■», 7 — «ДЛЯ ВЫБОРА: « ИЛИ »».
        /// </summary>
        public void Fill(string[] l, AdmMachine m, string notReadyText)
        {
            QrRows = null;
            switch (State)
            {
                case Sub.CollectorAuth:
                    l[2] = "ВСТАВЬТЕ КАРТУ"; l[6] = "ОТМЕНА ■"; return;
                case Sub.CashierAuth: case Sub.EngineerAuth:
                    l[2] = "СЛЕДУЙТЕ КОМАНДАМ"; l[3] = "НА ТЕРМИНАЛЕ"; l[6] = "ОТМЕНА ■"; return;
                case Sub.NoData:
                    l[2] = Title(Current); l[4] = "НЕТ ОПЕРАЦИЙ"; return;
                case Sub.Depositing:
                    // как в инструкции для кассира: НОМИНАЛ / СУММА / ДЛЯ ЗАВЕРШЕНИЯ / НАЖМИТЕ ■
                    l[2] = "НОМИНАЛ: " + (LastNote > 0 ? LastNote.ToString() : "***");
                    l[3] = "СУММА: " + (Sum > 0 ? Sum.ToString() : "***");
                    l[5] = "ДЛЯ ЗАВЕРШЕНИЯ"; l[6] = "НАЖМИТЕ ■"; return;
                case Sub.Printing:
                    l[2] = _printTitle; l[3] = _printLine; l[5] = "СЛЕДУЙТЕ КОМАНДАМ"; l[6] = "НА ТЕРМИНАЛЕ"; return;
                case Sub.TakeReceipt:
                    l[2] = _printTitle; l[3] = _printLine; l[5] = "ЗАБЕРИТЕ ЧЕК"; return;
                case Sub.Cancelled:
                    l[2] = "ОПЕРАЦИЯ ОТМЕНЕНА"; return;
                case Sub.Password:
                    l[1] = "КЛЮЧ № 1";
                    l[2] = new string(_pwd) + "  OK";
                    l[3] = _cursor < 6 ? new string(' ', _cursor) + "_" : "        __";
                    l[5] = "ВЫБОР ВВОД ▶";
                    l[6] = "СМЕНА ПОЗИЦИИ « ИЛИ »";
                    return;
                case Sub.PasswordLocked:
                    l[2] = "ПАРОЛЬ ЗАБЛОКИРОВАН"; l[3] = "ПЕРЕЗАГРУЗИТЕ АДМ"; return;
                case Sub.CommTesting:
                    l[2] = "ТЕСТ СВЯЗИ"; l[4] = "ПРОВЕРКА..."; return;
                case Sub.CommDone:
                    // результат печатается на терминале: «Проверка связи — Успешно / Ошибка»
                    l[2] = "ТЕСТ СВЯЗИ"; l[4] = m.LineOk("XP6") ? "УСПЕШНО" : "ОШИБКА"; l[5] = "ЗАБЕРИТЕ ЧЕК"; return;
            }
            switch (Current)
            {
                case Page.Ready:
                    l[2] = Unfinished && notReadyText == null ? "ОПЕРАЦИЯ НЕ ЗАВЕРШЕНА" : notReadyText ?? "ГОТОВ К РАБОТЕ";
                    l[5] = "СТАРТ ▶"; l[7] = Choose; break;
                case Page.Ident:
                case Page.ServiceRequest:
                    // как на видео: заголовок подчёркнут, слева С/Н и ТИД, справа QR, над нижней строкой — черта
                    l[0] = Title(Current); l[2] = "С/Н:"; l[3] = SerialNumber; l[4] = "ТИД:"; l[5] = Tid; l[7] = Choose;
                    QrRows = Current == Page.Ident ? QrIdent : QrRequest; break;
                default:
                    if (Current == Page.Service) l[0] = m.VersionLine; // версия ПО — только на экране «СЕРВИС»
                    l[2] = Title(Current); l[5] = "СТАРТ ▶"; l[6] = "ОТМЕНА ■"; l[7] = Choose; break;
            }
        }
    }
}
