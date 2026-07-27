namespace PanMemory.Domain.Exceptions;

public class FundNavFetchException : Exception
{
    public string FundCode { get; }
    public FundNavFetchException(string fundCode, string message, Exception? inner = null)
        : base(message, inner) => FundCode = fundCode;
}
