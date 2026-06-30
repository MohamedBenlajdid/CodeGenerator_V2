using Agriculture_System_V1_DAL.DTOs;
using Agriculture_System_V1_DAL.Executor;
using Agriculture_System_V1_DAL.Mapper;
using Agriculture_System_V1_DAL.SqlParameters;
using BaseRepository;
using System;
using System.Collections.Generic;

namespace Agriculture_System_V1_DAL.Repositories;

/// <summary>
/// DAL repository for Cities. All DB calls go through stored procedures.
/// </summary>
public class CitiesRepository : BaseRepository
{
    /// <summary>
    /// Inject shared DbExecutor (created once per request/session).
    /// </summary>
    public CitiesRepository(DbExecutor db) : base(db) { }

    #region INSERT
    /// <summary>
    /// Insert a new Cities record. Returns the new identity PK.
    /// </summary>
    public int Insert(CitiesDto dto)
    {
        var result = ExecuteScalar("sp_Cities_Create",
            SqlParameterFactory.Create("@CountryId", dto.CountryId),
            SqlParameterFactory.Create("@Name", dto.Name),
            SqlParameterFactory.Create("@NewCityId", dto.NewCityId)
        );
        return Convert.ToInt32(result);
    }
    #endregion

    #region UPDATE
    /// <summary>
    /// Update an existing Cities. Returns rows affected.
    /// </summary>
    public int Update(CitiesDto dto)
    {
        return Convert.ToInt32(ExecuteScalar("sp_Cities_Update",
            SqlParameterFactory.Create("@CityId", dto.CityId),
            SqlParameterFactory.Create("@CountryId", dto.CountryId),
            SqlParameterFactory.Create("@Name", dto.Name),
            SqlParameterFactory.Create("@IsActive", dto.IsActive)
        ));
    }
    #endregion

    #region DELETE
    /// <summary>
    /// Soft-delete (or hard-delete) a Cities by primary key. Returns rows affected.
    /// </summary>
    public int Delete(int cityId)
    {
        return Convert.ToInt32(ExecuteScalar("sp_Cities_Delete",
            SqlParameterFactory.Create("@CityId", cityId)
        ));
    }
    #endregion

    #region GET BY ID
    /// <summary>
    /// Retrieve a single Cities by its primary key. Returns null if not found.
    /// </summary>
    public CitiesDto? GetById(int cityId)
    {
        using var reader = ExecuteReader("sp_Cities_GetById",
            SqlParameterFactory.Create("@CityId", cityId));
        if (reader.Read())
            return DbMapper.Map<CitiesDto>(reader);
        return null;
    }
    #endregion

    #region GET ALL
    /// <summary>
    /// Retrieve all Cities records.
    /// </summary>
    public List<CitiesDto> GetAll()
    {
        var list = new List<CitiesDto>();
        using var reader = ExecuteReader("sp_Cities_GetAll");
        while (reader.Read())
            list.Add(DbMapper.Map<CitiesDto>(reader));
        return list;
    }
    #endregion

    #region EXISTENCE CHECKS
    /// <summary>
    /// Check whether a Cities exists matching given criteria.
    /// </summary>
    public bool IsCityNameExist(int countryId, string name, int ignoredCityId)
    {
        var result = ExecuteScalar("sp_Cities_IsCityNameExist",
            SqlParameterFactory.Create("@CountryId", countryId),
            SqlParameterFactory.Create("@Name", name),
            SqlParameterFactory.Create("@IgnoredCityId", ignoredCityId)
        );
        return Convert.ToInt32(result) == 1;
    }
    #endregion

    #region CUSTOM: sp_Cities_GetByCountry
    /// <summary>
    /// Auto-generated stub for stored procedure: sp_Cities_GetByCountry.
    /// </summary>
    public List<CitiesDto> GetByCountry(int countryId)
    {
        var list = new List<CitiesDto>();
        using var reader = ExecuteReader("sp_Cities_GetByCountry",
            SqlParameterFactory.Create("@CountryId", countryId)
        );
        while (reader.Read())
            list.Add(DbMapper.Map<CitiesDto>(reader));
        return list;
    }
    #endregion

    #region CUSTOM: sp_Cities_GetByName
    /// <summary>
    /// Auto-generated stub for stored procedure: sp_Cities_GetByName.
    /// </summary>
    public List<CitiesDto> GetByName(string name)
    {
        var list = new List<CitiesDto>();
        using var reader = ExecuteReader("sp_Cities_GetByName",
            SqlParameterFactory.Create("@Name", name)
        );
        while (reader.Read())
            list.Add(DbMapper.Map<CitiesDto>(reader));
        return list;
    }
    #endregion

}
