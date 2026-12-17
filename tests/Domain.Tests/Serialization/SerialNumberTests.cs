using PharmaTrace.Domain.Serialization;

namespace PharmaTrace.Domain.Tests.Serialization;

public class SerialNumberTests
{
    [Fact]
    public void Creates_different_serials_without_confusing_characters()
    {
        var serials = SerialNumber.CreateMany(100_000);

        Assert.Equal(100_000, serials.Distinct().Count());
        Assert.All(serials, serial =>
        {
            Assert.Equal(12, serial.Length);
            Assert.DoesNotContain(serial, character => "01OIL".Contains(character) || char.IsLower(character));
        });
    }

    [Fact]
    public void Does_not_create_zero_serials() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SerialNumber.CreateMany(0));

    [Fact]
    public void The_code_of_a_box_uses_the_GS1_format() =>
        Assert.Equal(
            "(01)09506000134352(17)280105(10)B-1(21)7KX4M9QZ2HTB",
            BoxCode.Create("09506000134352", new DateOnly(2028, 1, 5), "B-1", "7KX4M9QZ2HTB"));
}
