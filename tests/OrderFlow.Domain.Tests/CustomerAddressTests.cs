using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>R9: the billing address printed on an invoice is the street address, city and country joined by commas.</summary>
public class CustomerAddressTests
{
    [Fact]
    public void The_full_address_joins_street_city_and_country_with_commas()
    {
        var customer = new Customer { Address = "Khreshchatyk St 22, apt 5", City = "Kyiv", Country = "Ukraine" };

        var fullAddress = customer.FullAddress;

        fullAddress.Should().Be("Khreshchatyk St 22, apt 5, Kyiv, Ukraine", "the three parts are joined by \", \"");
    }

    [Fact]
    public void An_empty_city_leaves_two_commas_side_by_side_in_the_full_address()
    {
        var customer = new Customer { Address = "Svobody Ave 10", City = "", Country = "Ukraine" };

        var fullAddress = customer.FullAddress;

        fullAddress.Should().Be("Svobody Ave 10, , Ukraine", "an empty part is not skipped: \"Svobody Ave 10\" + \", \" + \"\" + \", \" + \"Ukraine\"");
    }
}
