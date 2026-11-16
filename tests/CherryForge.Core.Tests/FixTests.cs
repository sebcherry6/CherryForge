using CherryForge.Core.Numerics;

namespace CherryForge.Core.Tests;

public class FixTests
{
    [Fact]
    public void Whole_numbers_convert_both_ways()
    {
        Fix seven = 7;

        Assert.Equal(7, seven.ToInt());
        Assert.Equal(7f, seven.ToFloat());
    }

    [Fact]
    public void Arithmetic_matches_what_you_would_expect()
    {
        var a = Fix.Parse("2.5");
        var b = Fix.Parse("1.5");

        Assert.Equal(Fix.Parse("4"), a + b);
        Assert.Equal(Fix.One, a - b);
        Assert.Equal(Fix.Parse("3.75"), a * b);
        Assert.Equal(Fix.Parse("-2.5"), -a);
    }

    [Fact]
    public void Negative_numbers_round_down()
    {
        Assert.Equal(-1, Fix.Parse("-0.5").ToInt());
        Assert.Equal(0, Fix.Parse("0.5").ToInt());
    }

    [Fact]
    public void Parsing_a_string_and_converting_the_same_float_agree()
    {
        // both routes are used: files are read as float today, and both must give the identical value
        Assert.Equal(Fix.Parse("0.44").Raw, Fix.FromFloat(0.44f).Raw);
        Assert.Equal(Fix.Parse("-8.4").Raw, Fix.FromFloat(-8.4f).Raw);
    }

    [Fact]
    public void Helpers_work()
    {
        Fix minusThree = -3;

        Assert.Equal((Fix)3, Fix.Abs(minusThree));
        Assert.Equal(-1, Fix.Sign(minusThree));
        Assert.Equal((Fix)5, Fix.Clamp(9, 0, 5));
    }
}
