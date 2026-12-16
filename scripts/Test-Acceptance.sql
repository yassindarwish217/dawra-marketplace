-- Run against a freshly seeded development database. All row changes roll back.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @code INT, @part INT;
    -- Add a second store to the seeded order and leave its other delivery intact.
    INSERT INTO dbo.SubOrder (order_id, business_id, status, total_price, delivery_fee)
    VALUES (7, 1, 'Placed', 60, 20);
    SET @part = SCOPE_IDENTITY();

    EXEC @code = dbo.Accept_SubOrder @part, 5;
    IF @code <> -4 OR EXISTS (SELECT 1 FROM dbo.Delivery WHERE suborder_id = @part)
        THROW 51000, 'Another partner could accept the order.', 1;

    -- With every rider offline the store can still accept; the part waits for a rider.
    UPDATE dbo.Rider SET is_available = 0 WHERE zone_id = 1;
    EXEC @code = dbo.Accept_SubOrder @part, 4;
    IF @code <> 0 OR NOT EXISTS (SELECT 1 FROM dbo.SubOrder WHERE suborder_id = @part AND status = 'Accepted')
       OR EXISTS (SELECT 1 FROM dbo.Delivery WHERE suborder_id = @part)
        THROW 51001, 'Acceptance without a free rider did not wait for one.', 1;

    -- A rider going online picks up the waiting part.
    EXEC @code = dbo.Set_Rider_Availability 12, 1;
    IF @code <> 0 OR NOT EXISTS (SELECT 1 FROM dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id = d.suborder_id
                                 WHERE d.suborder_id = @part AND d.rider_id = 12 AND s.status = 'Assigned')
        THROW 51002, 'A rider going online was not dispatched.', 1;

    EXEC @code = dbo.Accept_SubOrder @part, 4;
    IF @code <> -4 OR (SELECT COUNT(*) FROM dbo.Delivery WHERE suborder_id = @part) <> 1
        THROW 51003, 'Repeated acceptance was not rejected.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Delivery WHERE suborder_id = 11 AND rider_id = 12)
        THROW 51004, 'The other store delivery changed.', 1;
    ROLLBACK;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
END CATCH;
