namespace Library.REST.Models;

/// <summary>Одна позиція в історії видач читача — наслідок зв'язку багато-до-багатьох.</summary>
public class BorrowModel
{
    /// <summary>Публічний ключ самої видачі; за ним книга повертається або бронюється.</summary>
    public Guid Id { get; set; }

    public Guid BookId { get; set; }

    public string BookTitle { get; set; } = string.Empty;

    public DateTime BorrowedAt { get; set; }

    /// <summary>Null означає, що книгу ще не повернули.</summary>
    public DateTime? ReturnedAt { get; set; }
}
