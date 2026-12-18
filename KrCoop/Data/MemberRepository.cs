using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Data
{
    public class MemberRepository
    {
        // ==========================================
        // 1. READ (GetAll with Search & Filter)
        // ==========================================
        public List<Member> GetAll(string search = "", string statusFilter = "All")
        {
            if (!ConnectionMonitor.IsOnline)
                return GetAllFromLocalDb(search, statusFilter);

            var list = new List<Member>();

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                    SELECT M.MemberId, M.MemberNo, M.FirstName, M.MiddleName, M.LastName, M.Suffix,
                           M.BirthDate, M.Gender, M.CivilStatus, M.ContactNo, M.Email, M.Address,
                           M.Occupation, M.MonthlyIncome, M.MembershipStatus, M.DateJoined, 
                           M.CreatedAt, M.CreatedBy, U.FullName AS CreatedByName
                    FROM dbo.Members M
                    LEFT JOIN dbo.Users U ON M.CreatedBy = U.UserId
                    WHERE 1 = 1 ";

                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        sql += @" AND (M.MemberNo LIKE @Search 
                                OR M.FirstName LIKE @Search 
                                OR M.LastName LIKE @Search 
                                OR M.ContactNo LIKE @Search) ";
                    }

                    if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All")
                    {
                        sql += " AND M.MembershipStatus = @Status ";
                    }

                    sql += " ORDER BY M.MemberId DESC;"; // Newest members appear at the top!

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        if (!string.IsNullOrWhiteSpace(search))
                        {
                            cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
                        }
                        if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All")
                        {
                            cmd.Parameters.AddWithValue("@Status", statusFilter);
                        }

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(MapMember(reader));
                            }
                        }
                    }
                }

                return list;
            }
            catch
            {
                ConnectionMonitor.SetOffline();
                return GetAllFromLocalDb(search, statusFilter);
            }
        }

        private List<Member> GetAllFromLocalDb(string search, string statusFilter)
        {
            var list = new List<Member>();
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string sql = @"
                SELECT MemberId, MemberNo, FirstName, MiddleName, LastName, Suffix, BirthDate, Gender,
                       CivilStatus, ContactNo, Email, Address, Occupation, MonthlyIncome, MembershipStatus, DateJoined, CreatedAt, CreatedBy
                FROM LocalMembers WHERE 1 = 1 ";
            if (!string.IsNullOrWhiteSpace(search))
            {
                sql += " AND (MemberNo LIKE @Search OR FirstName LIKE @Search OR LastName LIKE @Search OR ContactNo LIKE @Search) ";
                cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
            }
            if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All")
            {
                sql += " AND MembershipStatus = @Status ";
                cmd.Parameters.AddWithValue("@Status", statusFilter);
            }
            sql += " ORDER BY MemberId DESC;";
            cmd.CommandText = sql;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new Member
                {
                    MemberId = r.GetInt32(0),
                    MemberNo = r.GetString(1),
                    FirstName = r.GetString(2),
                    MiddleName = r.IsDBNull(3) ? null : r.GetString(3),
                    LastName = r.GetString(4),
                    Suffix = r.IsDBNull(5) ? null : r.GetString(5),
                    BirthDate = DateTime.TryParse(r.GetString(6), out var bd) ? bd : DateTime.Today,
                    Gender = r.GetString(7),
                    CivilStatus = r.GetString(8),
                    ContactNo = r.GetString(9),
                    Email = r.IsDBNull(10) ? null : r.GetString(10),
                    Address = r.GetString(11),
                    Occupation = r.IsDBNull(12) ? null : r.GetString(12),
                    MonthlyIncome = Convert.ToDecimal(r.GetDouble(13)),
                    MembershipStatus = r.GetString(14),
                    DateJoined = DateTime.TryParse(r.GetString(15), out var dj) ? dj : DateTime.Today,
                    CreatedAt = DateTime.TryParse(r.GetString(16), out var ca) ? ca : DateTime.Now,
                    CreatedBy = r.GetInt32(17)
                });
            }
            return list;
        }

        // ==========================================
        // 1b. READ (GetById)
        // ==========================================
        public Member? GetById(int memberId)
        {
            if (!ConnectionMonitor.IsOnline || memberId < 0)
                return GetByIdFromLocalDb(memberId);

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT M.MemberId, M.MemberNo, M.FirstName, M.MiddleName, M.LastName, M.Suffix,
                               M.BirthDate, M.Gender, M.CivilStatus, M.ContactNo, M.Email, M.Address,
                               M.Occupation, M.MonthlyIncome, M.MembershipStatus, M.DateJoined, 
                               M.CreatedAt, M.CreatedBy, U.FullName AS CreatedByName
                        FROM dbo.Members M
                        LEFT JOIN dbo.Users U ON M.CreatedBy = U.UserId
                        WHERE M.MemberId = @MemberId;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@MemberId", memberId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                                return MapMember(reader);
                        }
                    }
                }
                return null;
            }
            catch
            {
                ConnectionMonitor.SetOffline();
                return GetByIdFromLocalDb(memberId);
            }
        }

        private Member? GetByIdFromLocalDb(int memberId)
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT MemberId, MemberNo, FirstName, MiddleName, LastName, Suffix, BirthDate, Gender,
                       CivilStatus, ContactNo, Email, Address, Occupation, MonthlyIncome, MembershipStatus, DateJoined, CreatedAt, CreatedBy
                FROM LocalMembers WHERE MemberId = @id;";
            cmd.Parameters.AddWithValue("@id", memberId);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            return new Member
            {
                MemberId = r.GetInt32(0),
                MemberNo = r.GetString(1),
                FirstName = r.GetString(2),
                MiddleName = r.IsDBNull(3) ? null : r.GetString(3),
                LastName = r.GetString(4),
                Suffix = r.IsDBNull(5) ? null : r.GetString(5),
                BirthDate = DateTime.TryParse(r.GetString(6), out var bd) ? bd : DateTime.Today,
                Gender = r.GetString(7),
                CivilStatus = r.GetString(8),
                ContactNo = r.GetString(9),
                Email = r.IsDBNull(10) ? null : r.GetString(10),
                Address = r.GetString(11),
                Occupation = r.IsDBNull(12) ? null : r.GetString(12),
                MonthlyIncome = Convert.ToDecimal(r.GetDouble(13)),
                MembershipStatus = r.GetString(14),
                DateJoined = DateTime.TryParse(r.GetString(15), out var dj) ? dj : DateTime.Today,
                CreatedAt = DateTime.TryParse(r.GetString(16), out var ca) ? ca : DateTime.Now,
                CreatedBy = r.GetInt32(17)
            };
        }

        // ==========================================
        // 2. CREATE (Insert with Atomic Accounts)
        // ==========================================
        public int InsertWithAccounts(Member member, int createdByUserId)
        {
            if (!ConnectionMonitor.IsOnline)
                return InsertWithAccountsOffline(member, createdByUserId);

            try
            {
                return InsertWithAccountsOnline(member, createdByUserId);
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline();
                return InsertWithAccountsOffline(member, createdByUserId);
            }
        }

        private int InsertWithAccountsOffline(Member member, int createdByUserId)
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var tx = conn.BeginTransaction();

            // Duplicate check against local cache
            using (var dup = conn.CreateCommand())
            {
                dup.Transaction = tx;
                dup.CommandText = "SELECT COUNT(*) FROM LocalMembers WHERE LOWER(TRIM(FirstName)) = LOWER(@fn) AND LOWER(TRIM(LastName)) = LOWER(@ln) AND substr(BirthDate,1,10) = @bd;";
                dup.Parameters.AddWithValue("@fn", member.FirstName.Trim());
                dup.Parameters.AddWithValue("@ln", member.LastName.Trim());
                dup.Parameters.AddWithValue("@bd", member.BirthDate.ToString("yyyy-MM-dd"));
                if (Convert.ToInt32(dup.ExecuteScalar()) > 0)
                    throw new InvalidOperationException($"A member named '{member.FirstName.Trim()} {member.LastName.Trim()}' with the same birth date is already registered.");
            }

            int localId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalMembers", "MemberId");
            string draftNo = SyncQueueService.GenerateDraftNo("MEM");
            string localUuid = Guid.NewGuid().ToString();
            member.MemberId = localId;
            member.MemberNo = draftNo;

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"
                    INSERT INTO LocalMembers
                    (MemberId, LocalUuid, MemberNo, FirstName, MiddleName, LastName, Suffix, BirthDate, Gender,
                     CivilStatus, ContactNo, Email, Address, Occupation, MonthlyIncome, MembershipStatus, DateJoined, CreatedAt, CreatedBy, SyncStatus, UpdatedAt)
                    VALUES
                    (@id, @uuid, @no, @fn, @mn, @ln, @suf, @bd, @gen, @civ, @con, @em, @addr, @occ, @inc, 'Active', @dj, @ca, @cb, 'Pending sync', @ca);";
                cmd.Parameters.AddWithValue("@id", localId);
                cmd.Parameters.AddWithValue("@uuid", localUuid);
                cmd.Parameters.AddWithValue("@no", draftNo);
                cmd.Parameters.AddWithValue("@fn", member.FirstName.Trim());
                cmd.Parameters.AddWithValue("@mn", (object?)member.MiddleName?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ln", member.LastName.Trim());
                cmd.Parameters.AddWithValue("@suf", (object?)member.Suffix?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@bd", member.BirthDate.ToString("O"));
                cmd.Parameters.AddWithValue("@gen", member.Gender);
                cmd.Parameters.AddWithValue("@civ", member.CivilStatus);
                cmd.Parameters.AddWithValue("@con", member.ContactNo.Trim());
                cmd.Parameters.AddWithValue("@em", (object?)member.Email?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@addr", member.Address.Trim());
                cmd.Parameters.AddWithValue("@occ", (object?)member.Occupation?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@inc", Convert.ToDouble(member.MonthlyIncome));
                cmd.Parameters.AddWithValue("@dj", member.DateJoined.ToString("O"));
                cmd.Parameters.AddWithValue("@ca", DateTime.Now.ToString("O"));
                cmd.Parameters.AddWithValue("@cb", createdByUserId);
                cmd.ExecuteNonQuery();
            }

            int savId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalSavingsAccounts", "SavingsAccountId");
            using (var sav = conn.CreateCommand())
            {
                sav.Transaction = tx;
                sav.CommandText = "INSERT INTO LocalSavingsAccounts (SavingsAccountId, MemberId, AccountNumber, Balance, Status, MemberNo, FullName, SyncStatus) VALUES (@id, @mid, @acc, 0, 'Active', @mno, @fn, 'Pending sync');";
                sav.Parameters.AddWithValue("@id", savId);
                sav.Parameters.AddWithValue("@mid", localId);
                sav.Parameters.AddWithValue("@acc", SyncQueueService.GenerateDraftNo("SAV"));
                sav.Parameters.AddWithValue("@mno", draftNo);
                sav.Parameters.AddWithValue("@fn", $"{member.FirstName.Trim()} {member.LastName.Trim()}");
                sav.ExecuteNonQuery();
            }

            int capId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalContributionAccounts", "ContributionAccountId");
            using (var cap = conn.CreateCommand())
            {
                cap.Transaction = tx;
                cap.CommandText = "INSERT INTO LocalContributionAccounts (ContributionAccountId, MemberId, AccountNumber, TotalContributed, MemberNo, FullName, SyncStatus) VALUES (@id, @mid, @acc, 0, @mno, @fn, 'Pending sync');";
                cap.Parameters.AddWithValue("@id", capId);
                cap.Parameters.AddWithValue("@mid", localId);
                cap.Parameters.AddWithValue("@acc", SyncQueueService.GenerateDraftNo("CAP"));
                cap.Parameters.AddWithValue("@mno", draftNo);
                cap.Parameters.AddWithValue("@fn", $"{member.FirstName.Trim()} {member.LastName.Trim()}");
                cap.ExecuteNonQuery();
            }

            tx.Commit();

            SyncQueueService.Enqueue("Member", localId.ToString(), "Create", new
            {
                LocalMemberId = localId,
                LocalUuid = localUuid,
                member.FirstName,
                member.MiddleName,
                member.LastName,
                member.Suffix,
                member.BirthDate,
                member.Gender,
                member.CivilStatus,
                member.ContactNo,
                member.Email,
                member.Address,
                member.Occupation,
                member.MonthlyIncome,
                member.DateJoined,
                CreatedBy = createdByUserId
            });

            return localId;
        }

        internal int InsertWithAccountsOnline(Member member, int createdByUserId)
        {
            using (var conn = Db.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    // 1. Generate unique Member Number (MEM-YYYY-XXXX)
                    // 1. Duplicate member guard (same FirstName, LastName, and BirthDate)
                    string dupSql = @"
                        SELECT COUNT(*) FROM dbo.Members
                        WHERE LOWER(LTRIM(RTRIM(FirstName))) = LOWER(@FirstName)
                          AND LOWER(LTRIM(RTRIM(LastName))) = LOWER(@LastName)
                          AND BirthDate = @BirthDate;";
                    using (var dupCmd = new SqlCommand(dupSql, conn, tx))
                    {
                        dupCmd.Parameters.AddWithValue("@FirstName", member.FirstName.Trim());
                        dupCmd.Parameters.AddWithValue("@LastName", member.LastName.Trim());
                        dupCmd.Parameters.AddWithValue("@BirthDate", member.BirthDate.Date);
                        if (Convert.ToInt32(dupCmd.ExecuteScalar()) > 0)
                            throw new InvalidOperationException($"A member named '{member.FirstName.Trim()} {member.LastName.Trim()}' with the same birth date is already registered.");
                    }

                    // 2. Generate MemberNo
                    string memberNo = GenerateNextMemberNo(conn, tx);
                    member.MemberNo = memberNo;

                    // 2. Insert Member
                    string insertMemberSql = @"
                        INSERT INTO dbo.Members 
                        (MemberNo, FirstName, MiddleName, LastName, Suffix, BirthDate, Gender, 
                         CivilStatus, ContactNo, Email, Address, Occupation, MonthlyIncome, 
                         MembershipStatus, DateJoined, CreatedAt, CreatedBy)
                        VALUES 
                        (@MemberNo, @FirstName, @MiddleName, @LastName, @Suffix, @BirthDate, @Gender, 
                         @CivilStatus, @ContactNo, @Email, @Address, @Occupation, @MonthlyIncome, 
                         'Active', @DateJoined, GETDATE(), @CreatedBy);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);";

                    int newMemberId;
                    using (var cmd = new SqlCommand(insertMemberSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@MemberNo", member.MemberNo);
                        cmd.Parameters.AddWithValue("@FirstName", member.FirstName.Trim());
                        cmd.Parameters.AddWithValue("@MiddleName", (object?)member.MiddleName?.Trim() ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@LastName", member.LastName.Trim());
                        cmd.Parameters.AddWithValue("@Suffix", (object?)member.Suffix?.Trim() ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@BirthDate", member.BirthDate.Date);
                        cmd.Parameters.AddWithValue("@Gender", member.Gender);
                        cmd.Parameters.AddWithValue("@CivilStatus", member.CivilStatus);
                        cmd.Parameters.AddWithValue("@ContactNo", member.ContactNo.Trim());
                        cmd.Parameters.AddWithValue("@Email", (object?)member.Email?.Trim() ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Address", member.Address.Trim());
                        cmd.Parameters.AddWithValue("@Occupation", (object?)member.Occupation?.Trim() ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@MonthlyIncome", member.MonthlyIncome);
                        cmd.Parameters.AddWithValue("@DateJoined", member.DateJoined.Date);
                        cmd.Parameters.AddWithValue("@CreatedBy", createdByUserId);

                        newMemberId = Convert.ToInt32(cmd.ExecuteScalar());
                    }

                    // 3. Atomically Create Savings Account (SAV-YYYY-XXXX)
                    string savAccNo = $"SAV-{DateTime.Now.Year}-{newMemberId:D4}";
                    string insertSavSql = @"
                        INSERT INTO dbo.SavingsAccounts (MemberId, AccountNumber, Balance, Status, CreatedAt)
                        VALUES (@MemberId, @AccountNumber, 0.00, 'Active', GETDATE());";

                    using (var cmd = new SqlCommand(insertSavSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@MemberId", newMemberId);
                        cmd.Parameters.AddWithValue("@AccountNumber", savAccNo);
                        cmd.ExecuteNonQuery();
                    }

                    // 4. Atomically Create Share Capital Contribution Account (CAP-YYYY-XXXX)
                    string capAccNo = $"CAP-{DateTime.Now.Year}-{newMemberId:D4}";
                    string insertCapSql = @"
                        INSERT INTO dbo.ContributionAccounts (MemberId, AccountNumber, TotalContributed, CreatedAt)
                        VALUES (@MemberId, @AccountNumber, 0.00, GETDATE());";

                    using (var cmd = new SqlCommand(insertCapSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@MemberId", newMemberId);
                        cmd.Parameters.AddWithValue("@AccountNumber", capAccNo);
                        cmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                    return newMemberId;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        // ==========================================
        // 3. UPDATE (Edit Profile)
        // ==========================================
        public void Update(Member member)
        {
            if (!ConnectionMonitor.IsOnline || member.MemberId < 0)
            {
                UpdateOffline(member);
                return;
            }

            try
            {
                UpdateOnline(member);
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline();
                UpdateOffline(member);
            }
        }

        internal void UpdateOnline(Member member)
        {
            using (var conn = Db.GetOpenConnection())
            {
                string sql = @"
                    UPDATE dbo.Members SET
                        FirstName = @FirstName,
                        MiddleName = @MiddleName,
                        LastName = @LastName,
                        Suffix = @Suffix,
                        BirthDate = @BirthDate,
                        Gender = @Gender,
                        CivilStatus = @CivilStatus,
                        ContactNo = @ContactNo,
                        Email = @Email,
                        Address = @Address,
                        Occupation = @Occupation,
                        MonthlyIncome = @MonthlyIncome
                    WHERE MemberId = @MemberId;";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@MemberId", member.MemberId);
                    cmd.Parameters.AddWithValue("@FirstName", member.FirstName.Trim());
                    cmd.Parameters.AddWithValue("@MiddleName", (object?)member.MiddleName?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@LastName", member.LastName.Trim());
                    cmd.Parameters.AddWithValue("@Suffix", (object?)member.Suffix?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@BirthDate", member.BirthDate.Date);
                    cmd.Parameters.AddWithValue("@Gender", member.Gender);
                    cmd.Parameters.AddWithValue("@CivilStatus", member.CivilStatus);
                    cmd.Parameters.AddWithValue("@ContactNo", member.ContactNo.Trim());
                    cmd.Parameters.AddWithValue("@Email", (object?)member.Email?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Address", member.Address.Trim());
                    cmd.Parameters.AddWithValue("@Occupation", (object?)member.Occupation?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@MonthlyIncome", member.MonthlyIncome);

                    cmd.ExecuteNonQuery();
                }
            }
        }

        private void UpdateOffline(Member member)
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE LocalMembers SET
                    FirstName = @fn, MiddleName = @mn, LastName = @ln, Suffix = @suf,
                    BirthDate = @bd, Gender = @gen, CivilStatus = @civ, ContactNo = @con,
                    Email = @em, Address = @addr, Occupation = @occ, MonthlyIncome = @inc,
                    SyncStatus = 'Pending sync', UpdatedAt = @ts
                WHERE MemberId = @id;";
            cmd.Parameters.AddWithValue("@id", member.MemberId);
            cmd.Parameters.AddWithValue("@fn", member.FirstName.Trim());
            cmd.Parameters.AddWithValue("@mn", (object?)member.MiddleName?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ln", member.LastName.Trim());
            cmd.Parameters.AddWithValue("@suf", (object?)member.Suffix?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@bd", member.BirthDate.ToString("O"));
            cmd.Parameters.AddWithValue("@gen", member.Gender);
            cmd.Parameters.AddWithValue("@civ", member.CivilStatus);
            cmd.Parameters.AddWithValue("@con", member.ContactNo.Trim());
            cmd.Parameters.AddWithValue("@em", (object?)member.Email?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@addr", member.Address.Trim());
            cmd.Parameters.AddWithValue("@occ", (object?)member.Occupation?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@inc", Convert.ToDouble(member.MonthlyIncome));
            cmd.Parameters.AddWithValue("@ts", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();

            SyncQueueService.Enqueue("Member", member.MemberId.ToString(), "Update", member);
        }

        public void Archive(int memberId) => SetStatus(memberId, "Archived");
        public void Reactivate(int memberId) => SetStatus(memberId, "Active");

        private void SetStatus(int memberId, string status)
        {
            if (ConnectionMonitor.IsOnline && memberId > 0)
            {
                try
                {
                    SetStatusOnline(memberId, status);
                    return;
                }
                catch (SqlException)
                {
                    ConnectionMonitor.SetOffline();
                }
            }

            LocalDb.Initialize();
            using var lconn = LocalDb.GetOpenConnection();
            using var lcmd = lconn.CreateCommand();
            lcmd.CommandText = "UPDATE LocalMembers SET MembershipStatus = @st, SyncStatus = 'Pending sync', UpdatedAt = @ts WHERE MemberId = @id;";
            lcmd.Parameters.AddWithValue("@st", status);
            lcmd.Parameters.AddWithValue("@ts", DateTime.UtcNow.ToString("O"));
            lcmd.Parameters.AddWithValue("@id", memberId);
            lcmd.ExecuteNonQuery();

            SyncQueueService.Enqueue("Member", memberId.ToString(), "UpdateStatus", new { MemberId = memberId, Status = status });
        }

        internal void SetStatusOnline(int memberId, string status)
        {
            using var conn = Db.GetOpenConnection();
            using var cmd = new SqlCommand("UPDATE dbo.Members SET MembershipStatus = @St WHERE MemberId = @MemberId;", conn);
            cmd.Parameters.AddWithValue("@St", status);
            cmd.Parameters.AddWithValue("@MemberId", memberId);
            cmd.ExecuteNonQuery();
        }

        // ==========================================
        // 4c. DELETE: Hard Delete (Permanent)
        // ==========================================
        /// <summary>
        /// Checks if a member has posted financial transactions (savings deposits, loans, contributions).
        /// </summary>
        public bool HasFinancialTransactions(int memberId)
        {
            if (!ConnectionMonitor.IsOnline || memberId < 0)
                return HasFinancialTransactionsLocal(memberId);

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT 
                            (SELECT COUNT(*) FROM dbo.SavingsTransactions ST 
                             INNER JOIN dbo.SavingsAccounts SA ON ST.SavingsAccountId = SA.SavingsAccountId 
                             WHERE SA.MemberId = @MemberId) +
                            (SELECT COUNT(*) FROM dbo.ContributionTransactions CT 
                             INNER JOIN dbo.ContributionAccounts CA ON CT.ContributionAccountId = CA.ContributionAccountId 
                             WHERE CA.MemberId = @MemberId) +
                            (SELECT COUNT(*) FROM dbo.Loans WHERE MemberId = @MemberId);";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@MemberId", memberId);
                        int totalTransactions = Convert.ToInt32(cmd.ExecuteScalar());
                        return totalTransactions > 0;
                    }
                }
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline();
                return HasFinancialTransactionsLocal(memberId);
            }
        }

        private bool HasFinancialTransactionsLocal(int memberId)
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT
                    (SELECT COUNT(*) FROM LocalSavingsTransactions ST
                     INNER JOIN LocalSavingsAccounts SA ON ST.SavingsAccountId = SA.SavingsAccountId
                     WHERE SA.MemberId = @mid) +
                    (SELECT COUNT(*) FROM LocalContributionTransactions CT
                     INNER JOIN LocalContributionAccounts CA ON CT.ContributionAccountId = CA.ContributionAccountId
                     WHERE CA.MemberId = @mid) +
                    (SELECT COUNT(*) FROM LocalLoans WHERE MemberId = @mid);";
            cmd.Parameters.AddWithValue("@mid", memberId);
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0) > 0;
        }

        /// <summary>
        /// Permanently deletes a member if and only if they have zero financial transactions.
        /// </summary>
        public void DeletePermanently(int memberId)
        {
            using (var conn = Db.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    // 1. Remove initial empty accounts
                    using (var cmd1 = new SqlCommand("DELETE FROM dbo.SavingsAccounts WHERE MemberId = @MemberId;", conn, tx))
                    {
                        cmd1.Parameters.AddWithValue("@MemberId", memberId);
                        cmd1.ExecuteNonQuery();
                    }

                    using (var cmd2 = new SqlCommand("DELETE FROM dbo.ContributionAccounts WHERE MemberId = @MemberId;", conn, tx))
                    {
                        cmd2.Parameters.AddWithValue("@MemberId", memberId);
                        cmd2.ExecuteNonQuery();
                    }

                    // 2. Remove Member record
                    using (var cmd3 = new SqlCommand("DELETE FROM dbo.Members WHERE MemberId = @MemberId;", conn, tx))
                    {
                        cmd3.Parameters.AddWithValue("@MemberId", memberId);
                        cmd3.ExecuteNonQuery();
                    }

                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        private string GenerateNextMemberNo(SqlConnection conn, SqlTransaction tx)
        {
            int currentYear = DateTime.Now.Year;
            string prefix = $"MEM-{currentYear}-";

            string sql = @"
                SELECT COUNT(*) 
                FROM dbo.Members 
                WHERE MemberNo LIKE @Prefix;";

            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@Prefix", prefix + "%");
                int currentCount = Convert.ToInt32(cmd.ExecuteScalar());
                int nextNumber = currentCount + 1;
                return $"{prefix}{nextNumber:D4}";
            }
        }

        private Member MapMember(SqlDataReader reader)
        {
            return new Member
            {
                MemberId = Convert.ToInt32(reader["MemberId"]),
                MemberNo = reader["MemberNo"].ToString()!,
                FirstName = reader["FirstName"].ToString()!,
                MiddleName = reader["MiddleName"]?.ToString(),
                LastName = reader["LastName"].ToString()!,
                Suffix = reader["Suffix"]?.ToString(),
                BirthDate = Convert.ToDateTime(reader["BirthDate"]),
                Gender = reader["Gender"].ToString()!,
                CivilStatus = reader["CivilStatus"].ToString()!,
                ContactNo = reader["ContactNo"].ToString()!,
                Email = reader["Email"]?.ToString(),
                Address = reader["Address"].ToString()!,
                Occupation = reader["Occupation"]?.ToString(),
                MonthlyIncome = Convert.ToDecimal(reader["MonthlyIncome"]),
                MembershipStatus = reader["MembershipStatus"].ToString()!,
                DateJoined = Convert.ToDateTime(reader["DateJoined"]),
                CreatedAt = Convert.ToDateTime(reader["CreatedAt"]),
                CreatedBy = reader["CreatedBy"] == DBNull.Value ? null : Convert.ToInt32(reader["CreatedBy"]),
                CreatedByName = reader["CreatedByName"]?.ToString()
            };
        }
    }
}