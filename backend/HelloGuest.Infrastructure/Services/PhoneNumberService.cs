using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using PhoneNumbers;

namespace HelloGuest.Infrastructure.Services;

public sealed class PhoneNumberService : IPhoneNumberService
{
    private readonly PhoneNumberUtil _util = PhoneNumberUtil.GetInstance();

    public string NormalizeToE164(string phoneNumber, string defaultRegion = "IN")
    {
        if (!TryNormalizeToE164(phoneNumber, out var normalized, defaultRegion))
        {
            throw new DomainException("INVALID_PHONE", "Please enter a valid mobile / WhatsApp number.", 400);
        }

        return normalized;
    }

    public bool TryNormalizeToE164(string phoneNumber, out string normalized, string defaultRegion = "IN")
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(phoneNumber)) return false;

        try
        {
            var parsed = _util.Parse(phoneNumber.Trim(), defaultRegion);
            if (!_util.IsValidNumber(parsed))
            {
                return false;
            }

            normalized = _util.Format(parsed, PhoneNumberFormat.E164);
            return true;
        }
        catch (NumberParseException)
        {
            return false;
        }
    }
}
