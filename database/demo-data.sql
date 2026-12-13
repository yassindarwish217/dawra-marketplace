-- Synthetic data for a local Dawra demo.
USE DawraDemo;
GO
SET NOCOUNT ON;
GO
IF EXISTS (SELECT 1 FROM dbo.Zone) OR EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    PRINT '*** The tables are not empty. Run EXEC dropAllTables; EXEC createAllTables; first, then run this file again. ***';
    SET NOEXEC ON;
END
GO
    -- Anchor orders to installation day so default reporting periods include activity.
    DECLARE @now DATETIME = GETDATE();
    /* ---------------- Zones ---------------- */
    SET IDENTITY_INSERT dbo.Zone ON;
    INSERT INTO dbo.Zone (zone_id, zone_name, delivery_fee) VALUES
        (1, 'Maadi', 20.00),
        (2, 'Zamalek', 25.00),
        (3, 'New Cairo', 30.00),
        (4, 'Heliopolis', 15.00);
    SET IDENTITY_INSERT dbo.Zone OFF;

    /* ---------------- Users: 1-3 admins, 4-11 and 24 partners, 12-16 riders, 17-23 customers ---------------- */
    SET IDENTITY_INSERT dbo.Users ON;
    INSERT INTO dbo.Users (user_id, first_name, middle_name, last_name, username, password_hash, email, dob, account_status) VALUES
        (1, 'Mariam', NULL, 'Hassan', 'admin_demo', 'AQAAAAIAAYagAAAAENaVyEAM4YcAyY1AiBDUTDAxlse1py6iTo1/Gb7auuBaeU/GgPxz0HQ7kgSWIC+vKg==', 'admin_demo@example.test', '1983-02-08', 'Active'),
        (2, 'Omar', NULL, 'Samir', 'user02_demo', 'AQAAAAIAAYagAAAAEKxf89jld6h22M2Wx1BnnMGwj07WZn/wSbh7eHru/iBCGegJQ53+SpIsEPdh404UiA==', 'user02_demo@example.test', '1984-03-15', 'Active'),
        (3, 'Dina', NULL, 'Atef', 'user03_demo', 'AQAAAAIAAYagAAAAENCw4VU/cKomRv6bU+we/zIT+QeS5IFsLQ3qMOvdct24L45L2BeyRFPqeD32P7cXCQ==', 'user03_demo@example.test', '1985-04-22', 'Active'),
        (4, 'Karim', NULL, 'Adel', 'partner_demo', 'AQAAAAIAAYagAAAAEAYaLBJEP8O1fC/y2UDzomTdcHETBE5uXvCh0U2Vfa4+Gom9VnvL45Xg9TSTgHX0FQ==', 'partner_demo@example.test', '1986-05-02', 'Active'),
        (5, 'Layla', NULL, 'Farid', 'user05_demo', 'AQAAAAIAAYagAAAAED6Gc8ff/a0NB3oV2HoMP6l7PBZ6s/FFS6rxqiuR3+Ti7yI2d3ZMCBOQfdMhZ9kAlw==', 'user05_demo@example.test', '1987-06-09', 'Active'),
        (6, 'Hany', NULL, 'Mostafa', 'user06_demo', 'AQAAAAIAAYagAAAAEP6r1wJnFF00PJEYtVa/XfuRXvqBtONo/yN42oH58D6XEkXcs/rbonWdRBsx/TM08g==', 'user06_demo@example.test', '1988-07-16', 'Active'),
        (7, 'Rana', NULL, 'Amin', 'user07_demo', 'AQAAAAIAAYagAAAAEAFO4HqBNiiPC0u3LBu9m2DwnfowmAyRaLpj8VkoWswvtfvzL+E9yfSazslbipSSxg==', 'user07_demo@example.test', '1989-08-23', 'Active'),
        (8, 'Tarek', NULL, 'Sabry', 'user08_demo', 'AQAAAAIAAYagAAAAEKfVsKi4EtL/DJvHqDsrftrSNi8RnoGUo+Vno5TwZtFcnn2mCMJzAbcp7Ab3ngKrkw==', 'user08_demo@example.test', '1990-09-03', 'Active'),
        (9, 'Habiba', NULL, 'Kamal', 'user09_demo', 'AQAAAAIAAYagAAAAEMppdEz9xpSfDSbt2vR6rkIiRPhGXM24G/dOpdyW+h2Ubf5PDAxTZgedEfMy/YuP8A==', 'user09_demo@example.test', '1991-10-10', 'Active'),
        (10, 'Youssef', NULL, 'Nabil', 'user10_demo', 'AQAAAAIAAYagAAAAEAZVgN6nlcLrMjD39dw4ucYix4V96Y+bfxpARPo18T3TwbUh3ax4ZrpAptAVXatSTw==', 'user10_demo@example.test', '1992-11-17', 'Active'),
        (11, 'Nada', NULL, 'Helmy', 'user11_demo', 'AQAAAAIAAYagAAAAED3UwmJReJn7FR8C+N2FCZEyQYPvt9qd7RpSCgukkXS+Kv44j/vr5fur/ia67Nb9Jw==', 'user11_demo@example.test', '1993-12-24', 'Active'),
        (12, 'Ahmed', NULL, 'Saad', 'rider_demo', 'AQAAAAIAAYagAAAAEKeQFeDvdSO5QUXe47HlaekdH0o2IJb4S8bSOl++zgGE0+fg6SVjC1b02JKRqKi4TQ==', 'rider_demo@example.test', '1994-01-04', 'Active'),
        (13, 'Malak', NULL, 'Khaled', 'user13_demo', 'AQAAAAIAAYagAAAAEJIJ03MJa/42YGnz/SkZwU8HaRs3wt9XkpHbxBIisGhYxc2maa8ltki6zZM4edgVmA==', 'user13_demo@example.test', '1995-02-11', 'Active'),
        (14, 'Mohamed', NULL, 'Ashraf', 'user14_demo', 'AQAAAAIAAYagAAAAEJmGoxj1o2VqB7zk86ELd+k36pHFjUMTyi7f4HwmmPV3ZCCnN1lwaKRvKzUWKJrFxw==', 'user14_demo@example.test', '1996-03-18', 'Active'),
        (15, 'Farah', NULL, 'Ehab', 'user15_demo', 'AQAAAAIAAYagAAAAED6zBtrHTEGDe08xPt0wuyAW1xiR2aTCl/28ZUUKEy/PtM1643HrfAh61qR8MPG+Rw==', 'user15_demo@example.test', '1997-04-25', 'Active'),
        (16, 'Mostafa', NULL, 'Sherif', 'user16_demo', 'AQAAAAIAAYagAAAAEMh8JFkTPrgSYEbuZMKXdyNNOhtCTnJ18CK2SMrL5PgXJUg1pWtDMER45lpBOaqm9g==', 'user16_demo@example.test', '1998-05-05', 'Active'),
        (17, 'Salma', NULL, 'Ibrahim', 'customer_demo', 'AQAAAAIAAYagAAAAEMuzh+AR3eMPSsrZz9/a+QAvysKUk5uH8ijaYO5Q2Z7sdr1kjlP0SoHOraBw2y7XEA==', 'customer_demo@example.test', '1999-06-12', 'Active'),
        (18, 'Sara', NULL, 'Hossam', 'user18_demo', 'AQAAAAIAAYagAAAAEKpwAx1KbXdqiN37OIyoMvHx0KB+BhxfYgJyfCQgL1TxfIDm8HxRo8jNMBvJGsjEGQ==', 'user18_demo@example.test', '2000-07-19', 'Active'),
        (19, 'Omar', NULL, 'Fawzy', 'user19_demo', 'AQAAAAIAAYagAAAAEJ9ROcZ9rd6ztgzj9jn0Mtohdu6VpF50ab2Q2qXGt6xSlOQZHPb+HSCuKCT/krdKkw==', 'user19_demo@example.test', '1982-08-26', 'Active'),
        (20, 'Nadine', NULL, 'Salah', 'user20_demo', 'AQAAAAIAAYagAAAAEA5F0b8IfGa448PRk+ExXGDqzF1WQKiB9ZrkgmYDoB052Pi4Nu5Hh46ONpv2suVf/A==', 'user20_demo@example.test', '1983-09-06', 'Active'),
        (21, 'Amr', NULL, 'Tamer', 'user21_demo', 'AQAAAAIAAYagAAAAEAuALe+Kk5Q64eqLBHAoXy6SI9i8wd12Hie2tqmAk0R1/crp/fjJbQ3tRQL4YEU12w==', 'user21_demo@example.test', '1984-10-13', 'Blacklisted'),
        (22, 'Nour', NULL, 'Ali', 'user22_demo', 'AQAAAAIAAYagAAAAEEBAGNKXrWgO+cbF6F2ESXXjAqBL9BJ47OAAqyGiN0LdS8i/HKXq80bY+2DsmrPJKw==', 'user22_demo@example.test', '1985-11-20', 'Active'),
        (23, 'Ziad', NULL, 'Mahmoud', 'user23_demo', 'AQAAAAIAAYagAAAAEGiaxRauhfO6VOT1T6l0QgN/EmUjLXrcDu7oU9DCuj5kDcle8UojnOfdxhZIBKSMkQ==', 'user23_demo@example.test', '1986-12-27', 'Active'),
        (24, 'Hana', NULL, 'Emad', 'user24_demo', 'AQAAAAIAAYagAAAAELyDkL1gkcUuc9Hs5uvQPLO2/k0xxAwsTLvD8mH3LhymMTcH54v//HvX7bbk35p5ag==', 'user24_demo@example.test', '1987-01-07', 'Active');
    SET IDENTITY_INSERT dbo.Users OFF;

    INSERT INTO dbo.User_Phone (user_id, phone) VALUES
        (1, '00001000001'), (2, '00001000002'), (3, '00001000003'), (4, '00001000004'),
        (5, '00001000005'), (6, '00001000006'), (7, '00001000007'), (8, '00001000008'),
        (9, '00001000009'), (10, '00001000010'), (11, '00001000011'), (12, '00001000012'),
        (13, '00001000013'), (14, '00001000014'), (15, '00001000015'), (16, '00001000016'),
        (17, '00001000017'), (17, '00001000018'), (18, '00001000019'), (19, '00001000020'),
        (20, '00001000021'), (21, '00001000022'), (22, '00001000023'), (23, '00001000024'),
        (24, '00001000025');

    INSERT INTO dbo.Admin (admin_id, role, zone_id) VALUES
        (1, 'Super Admin', NULL),
        (2, 'Zone Admin', 1),
        (3, 'Zone Admin', 2);

    INSERT INTO dbo.Partner (partner_id) VALUES (4), (5), (6), (7), (8), (9), (10), (11), (24);

    INSERT INTO dbo.Rider (rider_id, vehicle_type, plate_no, license_no, is_available, zone_id) VALUES
        (12, 'Motorcycle', 'DEMO-01', 'DEMO-LICENSE-01', 1, 1),
        (13, 'Motorcycle', 'DEMO-02', 'DEMO-LICENSE-02', 1, 1),
        (14, 'Bicycle', 'DEMO-03', 'DEMO-LICENSE-03', 0, 1),
        (15, 'Motorcycle', 'DEMO-04', 'DEMO-LICENSE-04', 1, 2),
        (16, 'Car', 'DEMO-05', 'DEMO-LICENSE-05', 1, 3);

    INSERT INTO dbo.Customer (customer_id, wallet_balance) VALUES
        (17, 500.00),
        (18, 50.00),
        (19, 0.00),
        (20, 100.00),
        (21, 0.00),
        (22, 25.00),
        (23, 0.00);

    /* ---------------- Addresses (exactly one active address per customer) and cards ---------------- */
    SET IDENTITY_INSERT dbo.Address ON;
    INSERT INTO dbo.Address (address_id, description, is_active, customer_id, zone_id) VALUES
        (1, '18 Road 9, flat 4', 1, 17, 1),
        (2, '7 Brazil Street, floor 2', 0, 17, 2),
        (3, '22 Hassan Assem Street', 0, 17, 2),
        (4, '32 Road 250, Degla', 1, 18, 1),
        (5, '15 Ismail Mohamed Street', 1, 19, 2),
        (6, 'Villa 9, South Academy', 1, 20, 3),
        (7, '11 Road 233', 1, 21, 1),
        (8, '5 Street 151, Sarayat', 1, 22, 1),
        (9, '24 Baghdad Street, Korba', 0, 20, 4),
        (10, 'Office 6, Road 206', 0, 17, 1),
        (11, '12 Road 199, Degla', 1, 23, 1),
        (12, 'Building 8, South 90 Street', 0, 20, 3);
    SET IDENTITY_INSERT dbo.Address OFF;

    SET IDENTITY_INSERT dbo.Card ON;
    INSERT INTO dbo.Card (card_id, card_no, card_holder_name, expiration_date, customer_id) VALUES
        (1, '0000000000000001', 'Salma Ibrahim', DATEADD(year, 2, @now), 17),
        (2, '0000000000000002', 'Salma Ibrahim', DATEADD(year, 2, @now), 17),
        (3, '0000000000000003', 'Omar Fawzy', DATEADD(year, 2, @now), 19),
        (4, '0000000000000004', 'Nadine Salah', DATEADD(year, 2, @now), 20),
        (5, '0000000000000005', 'Sara Hossam', DATEADD(year, 2, @now), 18);
    SET IDENTITY_INSERT dbo.Card OFF;

    /* ---------------- Businesses ---------------- */
    SET IDENTITY_INSERT dbo.Business ON;
    INSERT INTO dbo.Business (business_id, name, description, link_website, opening_hour, closing_hour,
                              expected_delivery_time, status, suspension_reason, partner_id, zone_id) VALUES
        (1, 'Nile Kitchen', 'Cairo street food, crispy hawawshi and homemade rice pudding.', NULL, '00:00', '00:00', 30, 'Active', NULL, 4, 1),
        (2, 'Cairo Grill', 'Stone-baked pizzas and Italian desserts in Maadi.', NULL, '00:00', '00:00', 40, 'Active', NULL, 5, 1),
        (3, 'Basil Pharmacy', 'Everyday pharmacy essentials and personal care in Degla.', NULL, '00:00', '00:00', 25, 'Active', NULL, 6, 1),
        (4, 'Palm Table', 'Fresh sushi rolls, miso soup and matcha desserts.', NULL, '00:00', '00:00', 45, 'Active', NULL, 7, 2),
        (5, 'Gezira Care Pharmacy', 'A neighborhood pharmacy serving Zamalek.', NULL, '09:00', '21:00', 20, 'Pending', NULL, 8, 2),
        (6, 'Green Bakery', 'Egyptian pastries and semolina cakes.', NULL, '10:00', '02:00', 35, 'Suspended', 'Hygiene violation', 9, 3),
        (7, 'Garden Bites', 'Charcoal-grilled kebab, kofta and warm baladi bread.', NULL, '00:00', '00:00', 50, 'Active', NULL, 10, 3),
        (8, 'City Desserts', 'Traditional konafa and seasonal sweets.', NULL, '10:00', '23:00', 30, 'Rejected', NULL, 24, 3);
    SET IDENTITY_INSERT dbo.Business OFF;

    INSERT INTO dbo.Business_Phone (business_id, phone) VALUES
        (1, '00002000001'), (1, '00002000002'), (2, '00002000003'), (3, '00002000004'),
        (4, '00002000005'), (5, '00002000006'), (6, '00002000007'), (7, '00002000008'),
        (8, '00002000009');

    INSERT INTO dbo.Restaurant (business_id, cuisine_type, food_category) VALUES
        (1, 'Egyptian',  'Fast Food'),
        (2, 'Italian',   'Pizza'),
        (4, 'Japanese',  'Seafood'),
        (6, 'Egyptian',  'Desserts'),
        (7, 'Egyptian',  'Grills'),
        (8, 'Egyptian',  'Desserts');

    INSERT INTO dbo.Pharmacy (business_id, pharmacy_type) VALUES
        (3, 'Retail'),
        (5, 'Retail');

    /* ---------------- Blacklist: customer 21 was blacklisted by Zone Admin 2 ---------------- */
    INSERT INTO dbo.Blacklist (customer_id, admin_id, reason) VALUES
        (21, 2, 'Repeated payment disputes');

    /* ---------------- Products ---------------- */
    SET IDENTITY_INSERT dbo.Product ON;
    INSERT INTO dbo.Product (product_id, name, description, category, price, discount_amount, is_available, business_id) VALUES
        (1,  'Koshary Large',       'Large koshary box',        'Main Dishes', 60.00,  0.00,  1, 1),
        (2,  'Koshary Small',       'Small koshary box',        'Main Dishes', 40.00,  0.00,  1, 1),
        (3,  'Rice Pudding',        'Creamy rice pudding',      'Desserts',    25.00,  5.00,  1, 1),
        (4,  'Feteer',              'Egyptian pastry',          'Main Dishes', 80.00,  0.00,  0, 1),
        (5,  'Margherita Pizza',    'Tomato and mozzarella',    'Pizza',       120.00, 20.00, 1, 2),
        (6,  'Pepperoni Pizza',     'Spicy pepperoni',          'Pizza',       150.00, 0.00,  1, 2),
        (7,  'Tiramisu',            'Italian dessert',          'Desserts',    70.00,  0.00,  1, 2),
        (8,  'Panadol Extra',       'Pain relief, 24 tablets',  'Painkillers', 45.00,  0.00,  1, 3),
        (9,  'Vitamin C',           '1000 mg, 30 tablets',      'Vitamins',    90.00,  10.00, 1, 3),
        (10, 'Hand Sanitizer',      '250 ml',                   'Hygiene',     30.00,  0.00,  1, 3),
        (11, 'Salmon Roll',         '8 pieces',                 'Sushi',       180.00, 0.00,  1, 4),
        (12, 'Miso Soup',           'Hot soup',                 'Soups',       50.00,  0.00,  1, 4),
        (13, 'Green Tea Ice Cream', '2 scoops',                 'Desserts',    60.00,  0.00,  1, 4),
        (14, 'Aspirin',             '100 mg, 20 tablets',       'Painkillers', 20.00,  0.00,  1, 5),
        (15, 'Basbousa',            'Semolina cake',            'Desserts',    35.00,  0.00,  0, 6),
        (16, 'Mixed Grill',         'Kofta, kebab and chicken', 'Grill',       220.00, 0.00,  1, 7),
        (17, 'Kofta Sandwich',      'Grilled kofta',            'Sandwiches',  55.00,  0.00,  1, 7),
        (18, 'Hawawshi',            'Spiced meat bread',        'Main Dishes', 50.00,  0.00,  1, 1),
        (19, 'Face Mask',           'Box of 10',                'Hygiene',     15.00,  0.00,  1, 3),
        (20, 'Konafa',              'Cheese konafa',            'Desserts',    40.00,  0.00,  1, 8);
    SET IDENTITY_INSERT dbo.Product OFF;
    -- Remaining units after the historical orders below.
    UPDATE dbo.Product SET stock = CASE WHEN product_id IN (3, 10) THEN 4 ELSE 30 END;

    INSERT INTO dbo.Favorite_Business (customer_id, business_id) VALUES (17, 1), (18, 6);
    INSERT INTO dbo.Favorite_Product (customer_id, product_id) VALUES (17, 5), (19, 15);

    /* ---------------- Vouchers (Unused or Used; vouchers of a blacklisted customer are deleted) ---------------- */
    SET IDENTITY_INSERT dbo.Voucher ON;
    INSERT INTO dbo.Voucher (voucher_id, promo_code, is_percentage, amount, expiry_date, status, customer_id) VALUES
        (1, 'SARA30',    0, 30.00, DATEADD(year, 2, @now), 'Used',    18),
        (2, 'OMAR10',    1, 10.00, DATEADD(year, 2, @now), 'Used',    19),
        (3, 'WELCOME50', 0, 50.00, DATEADD(year, 2, @now), 'Unused',  17),
        (4, 'SAVE10',    1, 10.00, DATEADD(year, 2, @now), 'Unused',  17),
        (5, 'NOUR15',    0, 15.00, DATEADD(year, 2, @now), 'Used',    22),
        (6, 'OLD20',     0, 20.00, DATEADD(year, -1, @now), 'Unused',  20),
        (7, 'SARA25',    1, 25.00, DATEADD(year, 2, @now), 'Unused',  18);
    SET IDENTITY_INSERT dbo.Voucher OFF;

    /* ---------------- Carts: 1-8 checked out (orders 1-8), 9-15 active (at most one per address) ---------------- */
    SET IDENTITY_INSERT dbo.Cart ON;
    INSERT INTO dbo.Cart (cart_id, status, created_at, customer_id, address_id) VALUES
        (1,  'Checked Out', DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('11:50' AS datetime), 17, 1),
        (2,  'Checked Out', DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('18:50' AS datetime), 18, 4),
        (3,  'Checked Out', DATEADD(day, -15, CAST(CAST(@now AS date) AS datetime)) + CAST('12:50' AS datetime), 19, 5),
        (4,  'Checked Out', DATEADD(day, -10, CAST(CAST(@now AS date) AS datetime)) + CAST('19:50' AS datetime), 21, 7),
        (5,  'Checked Out', DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('13:50' AS datetime), 20, 6),
        (6,  'Checked Out', DATEADD(minute, -65, @now), 17, 1),
        (7,  'Checked Out', DATEADD(minute, -33, @now), 18, 4),
        (8,  'Checked Out', DATEADD(minute, -33, @now), 22, 8),
        (9,  'Active',      DATEADD(minute, -3, @now), 17, 1),
        (10, 'Active',      DATEADD(minute, -3, @now), 18, 4),
        (11, 'Active',      DATEADD(minute, -3, @now), 19, 5),
        (12, 'Active',      DATEADD(minute, -3, @now), 21, 7),
        (13, 'Active',      DATEADD(minute, -3, @now), 20, 6),
        (14, 'Active',      DATEADD(minute, -3, @now), 22, 8),
        (15, 'Active',      DATEADD(minute, -3, @now), 17, 3);
    SET IDENTITY_INSERT dbo.Cart OFF;

    INSERT INTO dbo.CartItem (cart_id, product_id, quantity, notes, unit_price) VALUES
        (1, 1, 2, 'Extra sauce', 60.00),
        (1, 5, 1, NULL,          100.00),
        (2, 8, 2, NULL,          45.00),
        (2, 3, 2, NULL,          20.00),
        (3, 11, 1, NULL,         180.00),
        (3, 12, 2, 'No onions',  50.00),
        (4, 7, 1, NULL,          70.00),
        (5, 16, 1, NULL,         220.00),
        (5, 15, 2, NULL,         35.00),
        (6, 2, 3, NULL,          40.00),
        (6, 10, 1, NULL,         30.00),
        (7, 9, 1, NULL,          80.00),
        (8, 6, 1, NULL,          150.00),
        (9, 1, 1, 'Extra sauce', NULL),
        (9, 8, 2, NULL,          NULL),
        (11, 12, 1, NULL,        NULL),
        (12, 1, 1, NULL,         NULL),
        (13, 17, 2, NULL,        NULL),
        (14, 4, 1, NULL,         NULL),
        (15, 11, 1, NULL,        NULL);

    /* ---------------- Orders, suborders, deliveries, payments, feedback ---------------- */
    SET IDENTITY_INSERT dbo.Orders ON;
    INSERT INTO dbo.Orders (order_id, order_date, status, discount_amount, total_amount, cart_id, zone_id, voucher_id) VALUES
        (1, DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:00' AS datetime), 'Delivered',   0.00,  260.00, 1, 1, NULL),
        (2, DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:00' AS datetime), 'Delivered',   30.00, 140.00, 2, 1, 1),
        (3, DATEADD(day, -15, CAST(CAST(@now AS date) AS datetime)) + CAST('13:00' AS datetime), 'Delivered',   28.00, 277.00, 3, 2, 2),
        (4, DATEADD(day, -10, CAST(CAST(@now AS date) AS datetime)) + CAST('20:00' AS datetime), 'Cancelled',   0.00,  90.00,  4, 1, NULL),
        (5, DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('14:00' AS datetime), 'Delivered',   0.00,  350.00, 5, 3, NULL),
        (6, DATEADD(minute, -55, @now), 'In Progress', 0.00,  190.00, 6, 1, NULL),
        (7, DATEADD(minute, -23, @now), 'Placed',      0.00,  100.00, 7, 1, NULL),
        (8, DATEADD(minute, -11, @now), 'Placed',      15.00, 155.00, 8, 1, 5);
    SET IDENTITY_INSERT dbo.Orders OFF;

    SET IDENTITY_INSERT dbo.SubOrder ON;
    INSERT INTO dbo.SubOrder (suborder_id, status, total_price, delivery_fee, order_id, business_id) VALUES
        (1,  'Delivered', 120.00, 20.00, 1, 1),
        (2,  'Delivered', 100.00, 20.00, 1, 2),
        (3,  'Delivered', 90.00,  20.00, 2, 3),
        (4,  'Delivered', 40.00,  20.00, 2, 1),
        (5,  'Delivered', 280.00, 25.00, 3, 4),
        (6,  'Cancelled', 70.00,  20.00, 4, 2),
        (7,  'Delivered', 220.00, 30.00, 5, 7),
        (8,  'Cancelled', 70.00,  30.00, 5, 6),
        (9,  'Picked Up', 120.00, 20.00, 6, 1),
        (10, 'Assigned',  30.00,  20.00, 6, 3),
        (11, 'Assigned',  80.00,  20.00, 7, 3),
        (12, 'Assigned',  150.00, 20.00, 8, 2);
    SET IDENTITY_INSERT dbo.SubOrder OFF;

    SET IDENTITY_INSERT dbo.Delivery ON;
    INSERT INTO dbo.Delivery (delivery_id, assigned_at, picked_up_at, delivered_at, tracking_time, rider_rating, suborder_id, rider_id) VALUES
        (1,  DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:00' AS datetime), DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:10' AS datetime), DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:40' AS datetime), 30,   5,    1,  12),
        (2,  DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:00' AS datetime), DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:15' AS datetime), DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:35' AS datetime), 20,   4,    2,  13),
        (3,  DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:00' AS datetime), DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:05' AS datetime), DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:30' AS datetime), 25,   4,    3,  12),
        (4,  DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:00' AS datetime), DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:10' AS datetime), DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:25' AS datetime), 15,   NULL, 4,  13),
        (5,  DATEADD(day, -15, CAST(CAST(@now AS date) AS datetime)) + CAST('13:00' AS datetime), DATEADD(day, -15, CAST(CAST(@now AS date) AS datetime)) + CAST('13:10' AS datetime), DATEADD(day, -15, CAST(CAST(@now AS date) AS datetime)) + CAST('13:45' AS datetime), 35,   5,    5,  15),
        (6,  DATEADD(day, -10, CAST(CAST(@now AS date) AS datetime)) + CAST('20:00' AS datetime), NULL,               NULL,               NULL, NULL, 6,  12),
        (7,  DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('14:00' AS datetime), DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('14:20' AS datetime), DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('15:00' AS datetime), 40,   3,    7,  16),
        (8,  DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('14:00' AS datetime), NULL,               NULL,               NULL, NULL, 8,  16),
        (9,  DATEADD(minute, -55, @now), DATEADD(minute, -35, @now), NULL,               NULL, NULL, 9,  12),
        (10, DATEADD(minute, -55, @now), NULL,               NULL,               NULL, NULL, 10, 13),
        (11, DATEADD(minute, -23, @now), NULL,               NULL,               NULL, NULL, 11, 12),
        (12, DATEADD(minute, -11, @now), NULL,               NULL,               NULL, NULL, 12, 13);
    SET IDENTITY_INSERT dbo.Delivery OFF;

    SET IDENTITY_INSERT dbo.Payment ON;
    INSERT INTO dbo.Payment (payment_id, amount, currency, method, transaction_date, refunded_amount, order_id, card_id) VALUES
        (1, 260.00, 'EGP', 'Card',   DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('12:00' AS datetime), 0.00,   1, 1),
        (2, 140.00, 'EGP', 'Wallet', DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('19:00' AS datetime), 0.00,   2, NULL),
        (3, 277.00, 'EGP', 'Card',   DATEADD(day, -15, CAST(CAST(@now AS date) AS datetime)) + CAST('13:00' AS datetime), 0.00,   3, 3),
        (4, 90.00,  'EGP', 'Cash',   DATEADD(day, -10, CAST(CAST(@now AS date) AS datetime)) + CAST('20:00' AS datetime), 90.00,  4, NULL),
        (5, 350.00, 'EGP', 'Card',   DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('14:00' AS datetime), 100.00, 5, 4),
        (6, 190.00, 'EGP', 'Card',   DATEADD(minute, -55, @now), 0.00,   6, 1),
        (7, 100.00, 'EGP', 'Cash',   DATEADD(minute, -23, @now), 0.00,   7, NULL),
        (8, 155.00, 'EGP', 'Wallet', DATEADD(minute, -11, @now), 0.00,   8, NULL);
    SET IDENTITY_INSERT dbo.Payment OFF;

    SET IDENTITY_INSERT dbo.Feedback ON;
    INSERT INTO dbo.Feedback (feedback_id, headline, description, rating, feedback_date, suborder_id) VALUES
        (1, 'Great koshary',   'Hot and tasty',              5, DATEADD(day, -19, CAST(CAST(@now AS date) AS datetime)) + CAST('13:00' AS datetime), 1),
        (2, 'Fast delivery',   'Medicine arrived quickly',   4, DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('20:00' AS datetime), 3),
        (3, 'Too sweet',       'Rice pudding was too sweet', 2, DATEADD(day, -18, CAST(CAST(@now AS date) AS datetime)) + CAST('20:05' AS datetime), 4),
        (4, 'Excellent sushi', 'Fresh fish',                 5, DATEADD(day, -15, CAST(CAST(@now AS date) AS datetime)) + CAST('14:30' AS datetime), 5),
        (5, 'Good grill',      'Generous portions',          4, DATEADD(day, -5, CAST(CAST(@now AS date) AS datetime)) + CAST('16:00' AS datetime), 7);
    SET IDENTITY_INSERT dbo.Feedback OFF;
PRINT 'Seed data loaded.';
GO
SET NOEXEC OFF;
GO
