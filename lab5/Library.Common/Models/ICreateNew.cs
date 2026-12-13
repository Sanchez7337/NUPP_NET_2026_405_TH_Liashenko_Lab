namespace Library.Common.Models;

/// <summary>Дозволяє створювати екземпляр через статичний CreateNew() всередині узагальненого коду.</summary>
public interface ICreateNew<TSelf> where TSelf : ICreateNew<TSelf>
{
    static abstract TSelf CreateNew();
}
