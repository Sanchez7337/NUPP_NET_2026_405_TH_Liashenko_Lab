using System.Text;

namespace Library.Common.Data;

public static class RandomData
{
    private static Random Shared => Random.Shared;

    private static readonly string[] MaleNames =
    [
        "Олександр", "Дмитро", "Іван", "Андрій", "Сергій", "Максим", "Юрій", "Богдан",
        "Тарас", "Остап", "Микола", "Роман", "Володимир", "Ярослав", "Степан"
    ];

    private static readonly string[] FemaleNames =
    [
        "Софія", "Анна", "Марія", "Оксана", "Тетяна", "Ірина", "Наталія", "Катерина",
        "Леся", "Галина", "Юлія", "Вікторія", "Христина", "Дарина", "Злата"
    ];

    private static readonly string[] Surnames =
    [
        "Шевченко", "Кравець", "Бойко", "Ткаченко", "Мельник",
        "Ковальчук", "Лисенко", "Марченко", "Гриценко", "Савченко", "Романюк", "Гаврилюк",
        "Дубовик", "Пилипенко", "Семенюк", "Гуцуляк", "Загороднюк", "Поліщук", "Верещак"
    ];

    private static readonly string[] Countries =
    [
        "Україна", "Польща", "Німеччина", "Франція", "Італія", "Грузія", "Канада",
        "Чехія", "Швеція", "Японія", "Аргентина", "Португалія"
    ];

    // іменники в родовому відмінку: "Основи [чого?] програмування"
    private static readonly string[] Subjects =
    [
        "програмування", "математики", "фізики", "кібернетики", "геології", "астрономії",
        "біології", "економіки", "філософії", "архітектури", "музикознавства", "хімії",
        "мовознавства", "картографії", "орнітології", "криміналістики", "етнографії",
        "гідродинаміки", "теорії ймовірностей", "дискретної математики"
    ];

    private static readonly string[] TitleForms =
    [
        "Основи", "Методи", "Довідник", "Словник", "Атлас", "Хроніка", "Огляд",
        "Дослідження", "Курс", "Збірник", "Практикум", "Нариси", "Регістр", "Календар"
    ];

    private static readonly string[] MagazineTitles =
    [
        "Вісник", "Альманах", "Бюлетень", "Журнал", "Обрій", "Пульс", "Хвилі", "Спостерігач"
    ];

    private static readonly string[] Categories =
    [
        "Техніка", "Наука", "Медицина", "Автомобілі", "Кулінарія", "Подорожі",
        "Історія", "Мистецтво", "Спорт", "Економіка"
    ];

    private static readonly string[] EmailDomains =
    [
        "example.com", "library.test", "reader.org", "unacon.example", "proton.example"
    ];

    private static readonly (string Cyrl, string Lat)[] Transliteration =
    [
        ("Х", "kh"), ("х", "kh"), ("Ш", "sh"), ("ш", "sh"), ("Щ", "shch"), ("щ", "shch"),
        ("Ю", "yu"), ("ю", "yu"), ("Я", "ya"), ("я", "ya"), ("Ж", "zh"), ("ж", "zh"),
        ("І", "i"), ("і", "i"), ("Ї", "i"), ("ї", "i"), ("Й", "i"), ("й", "i"),
        ("И", "y"), ("и", "y"), ("Ы", "y"), ("ы", "y"),
        ("Ґ", "g"), ("ґ", "g"), ("Є", "ye"), ("є", "ye"), ("Г", "h"), ("г", "h"),
        ("А", "a"), ("а", "a"), ("Б", "b"), ("б", "b"), ("В", "v"), ("в", "v"),
        ("Д", "d"), ("д", "d"), ("Е", "e"), ("е", "e"), ("З", "z"), ("з", "z"),
        ("К", "k"), ("к", "k"), ("Л", "l"), ("л", "l"), ("М", "m"), ("м", "m"),
        ("Н", "n"), ("н", "n"), ("О", "o"), ("о", "o"), ("П", "p"), ("п", "p"),
        ("Р", "r"), ("р", "r"), ("С", "s"), ("с", "s"), ("Т", "t"), ("т", "t"),
        ("У", "u"), ("у", "u"), ("Ф", "f"), ("ф", "f"), ("Ц", "ts"), ("ц", "ts"),
        ("Ч", "ch"), ("ч", "ch"), ("Ь", ""), ("ь", ""), ("'", ""),
    ];

    private static T Pick<T>(IReadOnlyList<T> items) => items[Shared.Next(items.Count)];

    public static int Int(int minInclusive, int maxInclusive) => Shared.Next(minInclusive, maxInclusive + 1);

    public static bool Chance(double probability) => Shared.NextDouble() < probability;

    public static string FullName()
    {
        var surname = Pick(Surnames);
        var given = Chance(0.5) ? Pick(FemaleNames) : Pick(MaleNames);
        return $"{surname} {given}";
    }

    public static string ShortFullName()
    {
        var surname = Pick(Surnames);
        var given = Chance(0.5) ? Pick(FemaleNames) : Pick(MaleNames);
        var second = Pick(MaleNames);
        return $"{surname} {given[0]}. {second[0]}.";
    }

    public static string Email()
    {
        var surname = Transliterate(Pick(Surnames));
        var given = Transliterate(Chance(0.5) ? Pick(FemaleNames) : Pick(MaleNames));
        return $"{surname}.{given}{Int(1, 99)}@{Pick(EmailDomains)}";
    }

    /// <summary>Логін із конкретної людини: email збігається з прізвищем та ім'ям у записі.</summary>
    public static string EmailFor(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var surname = parts.Length > 0 ? Transliterate(parts[0]) : "reader";
        var given = parts.Length > 1 ? Transliterate(parts[1]) : "a";

        if (string.IsNullOrEmpty(given))
        {
            given = "a";
        }

        return $"{surname}.{given}{Int(1, 99)}@{Pick(EmailDomains)}";
    }

    public static string BookTitle() => $"{Pick(TitleForms)} {Pick(Subjects)}";

    public static string MagazineTitle() => $"{Pick(MagazineTitles)} {Pick(Subjects)}";

    public static string Category() => Pick(Categories);

    public static string Country() => Pick(Countries);

    public static string Isbn()
    {
        var group = Int(0, 9);
        var publisher = Int(1000, 99999);
        var title = Int(10, 99);
        var check = Int(0, 9);
        return $"978-{group}-{publisher}-{title}-{check}";
    }

    private static string Transliterate(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var symbol in value)
        {
            var pair = Array.Find(Transliteration, item => item.Cyrl.Length == 1 && item.Cyrl[0] == symbol);

            if (pair.Cyrl is null)
            {
                builder.Append(symbol);
            }
            else
            {
                builder.Append(pair.Lat);
            }
        }

        return builder.ToString().ToLowerInvariant();
    }
}
