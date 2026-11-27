using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Common;
using CargoTrack.Business.Validators;
using CargoTrack.DTO.Cargos;
using CargoTrack.DTO.Customers;
using System.Text.RegularExpressions;
using CargoTrack.Entity.Entities;
using FluentValidation;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

public class CustomerService : ICustomerService
{
    private readonly IRepository<Customer> _customerRepository;
    private readonly IRepository<Address> _addressRepository;
    private readonly IRepository<City> _cityRepository;
    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IValidator<CustomerFormDto> _customerValidator;
    private readonly IValidator<AddressFormDto> _addressValidator;

    public CustomerService(
        IRepository<Customer> customerRepository,
        IRepository<Address> addressRepository,
        IRepository<City> cityRepository,
        IRepository<Cargo> cargoRepository,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IValidator<CustomerFormDto> customerValidator,
        IValidator<AddressFormDto> addressValidator)
    {
        _customerRepository = customerRepository;
        _addressRepository = addressRepository;
        _cityRepository = cityRepository;
        _cargoRepository = cargoRepository;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _customerValidator = customerValidator;
        _addressValidator = addressValidator;
    }

    public async Task<PagedResult<CustomerListDto>> GetPagedAsync(string? search, int page)
    {
        var query = _customerRepository.GetQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            // Gişede en sık arama telefonla yapılır (Phone'da index var)
            query = query.Where(c => c.Phone.Contains(term) || c.FirstName.Contains(term)
                                  || c.LastName.Contains(term) || (c.Email != null && c.Email.Contains(term)));
        }

        return await query
            .OrderBy(c => c.FirstName).ThenBy(c => c.LastName).ThenBy(c => c.Id)
            .ProjectToType<CustomerListDto>()
            .ToPagedResultAsync(page);
    }

    public async Task<CustomerDetailDto> GetDetailAsync(int id)
        => await _customerRepository.GetQueryable()
               .Where(c => c.Id == id)
               .ProjectToType<CustomerDetailDto>()
               .FirstOrDefaultAsync()
           ?? throw new NotFoundException("Müşteri bulunamadı.");

    public async Task<CustomerFormDto> GetForEditAsync(int id)
        => await _customerRepository.GetQueryable()
               .Where(c => c.Id == id)
               .ProjectToType<CustomerFormDto>()
               .FirstOrDefaultAsync()
           ?? throw new NotFoundException("Müşteri bulunamadı.");

    public async Task<int> CreateAsync(CustomerFormDto dto)
    {
        await _customerValidator.ValidateOrThrowAsync(dto);
        Normalize(dto);

        // Telefon bilerek benzersiz DEĞİL: aynı evde aynı numarayı kullanan iki kişi olabilir.
        // Hesap bağlama da telefonla yapılmaz (4.4: SMS doğrulaması yok → başkasının kargolarını görme riski).
        var customer = _mapper.Map<Customer>(dto);
        await _customerRepository.AddAsync(customer);
        await _unitOfWork.SaveChangesAsync();
        return customer.Id;
    }

    public async Task UpdateAsync(CustomerFormDto dto)
    {
        await _customerValidator.ValidateOrThrowAsync(dto);
        Normalize(dto);

        var customer = await _customerRepository.GetByIdAsync(dto.Id)
            ?? throw new NotFoundException("Müşteri bulunamadı.");

        // Not: Buradaki e-posta İLETİŞİM bilgisidir. Hesabı olan müşterinin giriş e-postası (AppUser.Email)
        // buradan değişmez; giriş bilgisini sadece kullanıcının kendisi değiştirmeli.
        _mapper.Map(dto, customer);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var customer = await _customerRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Müşteri bulunamadı.");

        if (customer.AppUserId is not null)
            throw new BusinessException("Siteye kayıtlı (hesabı olan) müşteri buradan silinemez.");

        var hasCargos = await _cargoRepository.AnyAsync(c => c.SenderCustomerId == id || c.ReceiverCustomerId == id);
        if (hasCargos)
            throw new BusinessException(
                $"{customer.FirstName} {customer.LastName} adına kargo kaydı var, silinemez. Kargo geçmişi korunmalıdır.");

        // Soft delete CASCADE ETMEZ: DB'deki "ON DELETE CASCADE" gerçek DELETE'te çalışır, bizimki bir UPDATE.
        // Adresleri kendimiz silmezsek "sahibi silinmiş" adresler listelerde görünmeye devam eder.
        var addresses = await _addressRepository.GetQueryable(asNoTracking: false)
            .Where(a => a.CustomerId == id)
            .ToListAsync();
        foreach (var address in addresses)
            _addressRepository.Delete(address);

        _customerRepository.Delete(customer);
        await _unitOfWork.SaveChangesAsync(); // müşteri + adresleri tek SaveChanges = tek transaction
    }

    public async Task AddAddressAsync(AddressFormDto dto)
    {
        await _addressValidator.ValidateOrThrowAsync(dto);

        if (!await _customerRepository.AnyAsync(c => c.Id == dto.CustomerId))
            throw new NotFoundException("Müşteri bulunamadı.");
        if (!await _cityRepository.AnyAsync(c => c.Id == dto.CityId))
            throw new BusinessException("Seçilen il bulunamadı.");

        var address = new Address
        {
            CustomerId = dto.CustomerId,
            Title = dto.Title.Trim(),
            CityId = dto.CityId,
            District = dto.District.Trim(),
            AddressLine = dto.AddressLine.Trim(),
            PostalCode = string.IsNullOrWhiteSpace(dto.PostalCode) ? null : dto.PostalCode.Trim()
        };

        await _addressRepository.AddAsync(address);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task DeleteAddressAsync(int customerId, int addressId)
    {
        // Adres GERÇEKTEN bu müşterinin mi? Sadece addressId'ye bakarsak URL'deki iki sayıdan biri
        // değiştirilerek başka müşterinin adresi silinebilir (IDOR'un küçük kardeşi).
        var address = await _addressRepository.GetQueryable(asNoTracking: false)
            .FirstOrDefaultAsync(a => a.Id == addressId && a.CustomerId == customerId)
            ?? throw new NotFoundException("Adres bulunamadı.");

        if (await _cargoRepository.AnyAsync(c => c.ReceiverAddressId == addressId))
            throw new BusinessException("Bu adrese gönderilmiş kargo var, adres silinemez.");

        _addressRepository.Delete(address);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<CustomerLookupDto>> FindByPhoneAsync(string? phone)
    {
        // KİŞİSEL VERİ: "Contains" ile kısmi arama YOK. "05" yazıp tüm müşteri listesini (ad + adres)
        // çekmek mümkün olmasın; gişede müşteri numarasını tam söyler.
        var normalized = phone?.Replace(" ", "").Trim();
        if (normalized is null || !Regex.IsMatch(normalized, ValidationPatterns.MobilePhone))
            return [];

        return await _customerRepository.GetQueryable()
            .Where(c => c.Phone == normalized)
            .OrderBy(c => c.FirstName).ThenBy(c => c.LastName)
            .Take(10)
            .Select(c => new CustomerLookupDto
            {
                Id = c.Id,
                FullName = c.FirstName + " " + c.LastName,
                Addresses = c.Addresses
                    .OrderBy(a => a.Title)
                    .Select(a => new AddressLookupDto
                    {
                        Id = a.Id,
                        CityId = a.CityId,
                        Text = a.Title + " - " + a.District + " / " + a.City.Name
                    })
                    .ToList()
            })
            .ToListAsync();
    }

    private static void Normalize(CustomerFormDto dto)
    {
        dto.FirstName = dto.FirstName.Trim();
        dto.LastName = dto.LastName.Trim();
        dto.Phone = dto.Phone.Trim();
        dto.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
    }
}
