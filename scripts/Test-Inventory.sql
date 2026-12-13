-- Exercise stock transitions on the seeded development database.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @code INT, @order INT, @stock INT = (SELECT stock FROM dbo.Product WHERE product_id=1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Cart WHERE cart_id=10 AND status='Active')
       OR EXISTS (SELECT 1 FROM dbo.CartItem WHERE cart_id=10)
        THROW 51010, 'Expected the empty seeded cart for customer 18.', 1;

    EXEC @code = dbo.Set_Inventory 5, 1, @stock, 999;
    IF @code = 0 THROW 51011, 'Another store changed inventory.', 1;
    EXEC @code = dbo.Set_Inventory 4, 1, @stock, 2;
    IF @code <> 0 THROW 51012, 'Could not set inventory.', 1;
    EXEC @code = dbo.Add_To_Cart 10, 1, 3, NULL;
    IF @code <> -7 THROW 51013, 'Cart exceeded stock.', 1;
    EXEC @code = dbo.Add_To_Cart 10, 1, 2, NULL;
    IF @code <> 0 THROW 51014, 'Cart failed.', 1;
    EXEC @code = dbo.Set_Inventory 4, 1, 2, 1;
    EXEC @code = dbo.Checkout_Cart 10, NULL, 'Cash', NULL;
    IF @code <> -6 OR EXISTS (SELECT 1 FROM dbo.Orders WHERE cart_id=10)
        THROW 51015, 'Checkout did not recheck stock.', 1;

    EXEC @code = dbo.Set_Inventory 4, 1, 1, 2;
    EXEC @code = dbo.Checkout_Cart 10, NULL, 'Cash', NULL;
    SELECT @order=order_id FROM dbo.Orders WHERE cart_id=10;
    IF @code <> 0 OR @order IS NULL OR EXISTS (SELECT 1 FROM dbo.h_BusinessProducts(1) WHERE product_id=1)
        THROW 51016, 'Sold-out product is still listed or checkout failed.', 1;
    EXEC @code = dbo.Set_Inventory 4, 1, 2, 99;
    IF @code <> -4 THROW 51017, 'Stale edit overwrote a sale.', 1;

    EXEC @code = dbo.Set_Inventory 4, 1, 0, 2147483647;
    IF @code <> -5 OR (SELECT stock FROM dbo.Product WHERE product_id=1) <> 0
        THROW 51020, 'Restocking left no room for cancellation.', 1;
    EXEC @code = dbo.Set_Inventory 4, 1, 0, 3;
    IF @code <> 0 THROW 51021, 'A safe restock was rejected.', 1;

    EXEC @code = dbo.Cancel_Order @order;
    IF @code <> 0 THROW 51018, 'Cancellation failed.', 1;
    EXEC @code = dbo.Cancel_Order @order;
    IF @code <> -4 OR (SELECT stock FROM dbo.Product WHERE product_id=1) <> 5
        THROW 51019, 'Cancellation did not restore stock exactly once.', 1;
    ROLLBACK;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
END CATCH;
