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

    UPDATE dbo.Rider SET is_available = 0 WHERE zone_id = 1;
    EXEC @code = dbo.Accept_SubOrder @part, 4;
    IF @code <> -8 OR NOT EXISTS (SELECT 1 FROM dbo.SubOrder WHERE suborder_id = @part AND status = 'Placed')
        THROW 51001, 'Failed dispatch did not leave the order pending.', 1;

    UPDATE dbo.Rider SET is_available = 1 WHERE rider_id = 12;
    EXEC @code = dbo.Accept_SubOrder @part, 4;
    IF @code <> 0 OR NOT EXISTS (SELECT 1 FROM dbo.Delivery WHERE suborder_id = @part AND rider_id = 12)
        THROW 51002, 'Could not retry acceptance.', 1;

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
