using PharmaTrace.Domain.Common;

namespace PharmaTrace.Domain.Tests.Common;

public class ScannedCodeTests
{
    private const string Gtin = "09506000134352";

    [Theory]
    [InlineData("(01)09506000134352(17)280430(10)A12(21)7KX4M9QZ2HTB")]
    [InlineData("]d2010950600013435217280430" + "10A12\u001d217KX4M9QZ2HTB")]
    [InlineData("0109506000134352" + "217kx4m9qz2htb\u001d10A12")]
    public void The_text_of_a_datamatrix_gives_the_gtin_and_the_serial(string text)
    {
        Assert.Equal(new ScannedCode(Gtin, "7KX4M9QZ2HTB"), ScannedCode.Read(text));
    }

    [Fact]
    public void A_typed_serial_has_no_gtin()
    {
        Assert.Equal(new ScannedCode(null, "7KX4M9QZ2HTB"), ScannedCode.Read(" 7kx4m9qz2htb "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("7KX4 M9QZ")]
    [InlineData("(01)09506000134353(21)7KX4M9QZ2HTB")]
    [InlineData("(01)09506000134352(10)A12")]
    [InlineData("0109506000134352992112")]
    public void Anything_else_cannot_be_read(string text)
    {
        Assert.Null(ScannedCode.Read(text));
    }
}
