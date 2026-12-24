-- More of Cairo for the demo: 12 invented restaurants with their partners and menus, 4 riders, fuller menus for the
-- first restaurants, and a photo and an Arabic name for every store and dish. Runs once, only with demo data turned on.
-- Rows are found by username and name, never by number, so an existing demo keeps its accounts, carts and orders.
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE username = 'partner_demo') RETURN;
SET NOCOUNT ON;

DECLARE @stores TABLE (username VARCHAR(30) PRIMARY KEY, first_name VARCHAR(30), last_name VARCHAR(30), password_hash VARCHAR(256),
    user_phone CHAR(11), store_phone CHAR(11), name VARCHAR(100), name_ar NVARCHAR(100), zone_name VARCHAR(50), cuisine VARCHAR(50), food VARCHAR(50),
    opens TIME, closes TIME, minutes INT, image VARCHAR(100), description VARCHAR(255), description_ar NVARCHAR(255));
INSERT INTO @stores VALUES
    ('partner_koshkelfoul_demo', 'Samir', 'Lotfy', 'AQAAAAIAAYagAAAAEI4KN6AeRzp8bgDmA01B+twcHX7uDdya5mqtFEOFMChWU7LNOeYSnPwLInHWv1V0Yw==',
     '00001000101', '00002000101', 'Koshk El Foul', N'كشك الفول', 'Maadi', 'Egyptian', 'Breakfast',
     '06:00', '02:00', 25, 'stores/koshk-el-foul.jpg', 'Slow-cooked foul, fresh taameya and warm baladi bread from sunrise.', N'فول على نار هادئة وطعمية طازجة وعيش بلدي ساخن من أول الصبح.'),
    ('partner_pattynine_demo', 'Marwan', 'Zaki', 'AQAAAAIAAYagAAAAEMbjjw3eWB2LTmoppw6grM/ysAzeNQ0Nhbm8CUjoiLkA5TlpIy2mduVlWslZRM0jGQ==',
     '00001000102', '00002000102', 'Patty Nine', N'باتي ناين', 'Maadi', 'American', 'Burgers',
     '12:00', '02:00', 35, 'stores/patty-nine.jpg', 'Smashed beef burgers, crisp fries and thick shakes.', N'برجر لحم سماش وبطاطس مقرمشة وميلك شيك غني.'),
    ('partner_shamcorner_demo', 'Yara', 'Halabi', 'AQAAAAIAAYagAAAAEJJTNVRz3KsdhiQxh9HpvMxDR0XlF6F16mPljtXr+z5W4FMgCYIzHyLqoSmvYiEVDA==',
     '00001000103', '00002000103', 'Sham Corner', N'ركن الشام', 'Zamalek', 'Syrian', 'Shawarma',
     '11:00', '03:00', 30, 'stores/sham-corner.jpg', 'Syrian shawarma, fresh mezze and grilled chicken.', N'شاورما سورية ومقبلات طازجة ودجاج مشوي.'),
    ('partner_masalalane_demo', 'Nadia', 'Mansour', 'AQAAAAIAAYagAAAAEIBg9bQE4e5CQv3DYGRfJ35dh4LmcqaZdrse/3mDWguVjFVl969/uKCcDotOGFH+Bw==',
     '00001000104', '00002000104', 'Masala Lane', N'ماسالا لين', 'Zamalek', 'Indian', 'Curry',
     '12:00', '00:00', 45, 'stores/masala-lane.jpg', 'Creamy curries, biryani and bread from the tandoor.', N'كاري كريمي وبرياني وخبز من فرن التندور.'),
    ('partner_islandcoffee_demo', 'Laila', 'Shawky', 'AQAAAAIAAYagAAAAEMH2NhniyIcEI7qQDk8v1/XSGiQIEN2aUq+DweQ5yqs7t6a8p4MzSN80q1AFjdiVBA==',
     '00001000105', '00002000105', 'Island Coffee & Bakes', N'آيلاند كوفي', 'Zamalek', 'Cafe', 'Breakfast',
     '07:00', '23:00', 20, 'stores/island-coffee.jpg', 'All-day breakfast, fresh bakes and good coffee.', N'فطار طوال اليوم ومخبوزات طازجة وقهوة مميزة.'),
    ('partner_woklantern_demo', 'Tamer', 'Ghali', 'AQAAAAIAAYagAAAAEGWkh4L3SzKajhECvOOptoWNqTIjdYZjkr4eGcpbwuxfD0x5Fo7HGiO/l85ysalpAA==',
     '00001000106', '00002000106', 'Wok Lantern', N'ووك لانترن', 'New Cairo', 'Chinese', 'Noodles',
     '12:00', '01:00', 40, 'stores/wok-lantern.jpg', 'Noodles, dumplings and quick dishes straight from the wok.', N'نودلز ودامبلينج وأطباق سريعة من مقلاة الووك.'),
    ('partner_crispcoop_demo', 'Hossam', 'Barakat', 'AQAAAAIAAYagAAAAEEVhlLCGz2fchPeiXF1CxF4jPQOaSMz9IkOJBoSEZCa7vvS1SvBiiUEAMVeFfHTTTQ==',
     '00001000107', '00002000107', 'Crisp Coop', N'كريسب كوب', 'New Cairo', 'American', 'Chicken',
     '11:00', '03:00', 30, 'stores/crisp-coop.jpg', 'Fried chicken with a loud crunch, hot wings and sides.', N'دجاج مقلي مقرمش وأجنحة حارة وأطباق جانبية.'),
    ('partner_leafandlentil_demo', 'Mona', 'Rashad', 'AQAAAAIAAYagAAAAEKN1H2P2lMUkQ66ZiVwL4vrotHVBCJBcVgHXv3boDZcEqVYdwI3D7rvHpJV6eMn9OQ==',
     '00001000108', '00002000108', 'Leaf & Lentil', N'ليف آند لنتل', 'New Cairo', 'Healthy', 'Salads',
     '09:00', '22:00', 25, 'stores/leaf-and-lentil.jpg', 'Filling salads, warm bowls and fresh juice.', N'سلطات مشبعة وأطباق دافئة وعصائر طازجة.'),
    ('partner_korbafeteer_demo', 'Ashraf', 'Naguib', 'AQAAAAIAAYagAAAAEB+vUwqApzv9p6oKH1YoCf/xEF47rBhEaZRwk9yS57CbaE91Mrl3DZzmHwtb6aIXRw==',
     '00001000109', '00002000109', 'Korba Feteer', N'فطير الكوربة', 'Heliopolis', 'Egyptian', 'Feteer',
     '00:00', '00:00', 35, 'stores/korba-feteer.jpg', 'Layered feteer from a stone oven, day and night.', N'فطير مورق من الفرن الحجري ليلًا ونهارًا.'),
    ('partner_bahrgrill_demo', 'Sherine', 'Kassem', 'AQAAAAIAAYagAAAAENz93rX9y7VvpIx1uQhM0ll4fxxRu4dwvkV14IX7wVka4+JBn2w8hj+XeYXPjaaJ7A==',
     '00001000110', '00002000110', 'Bahr Grill', N'بحر جريل', 'Heliopolis', 'Seafood', 'Seafood',
     '13:00', '01:00', 45, 'stores/bahr-grill.jpg', 'Fish and shrimp over charcoal, with rice and tahini.', N'أسماك وجمبري على الفحم مع الأرز والطحينة.'),
    ('partner_semolinastreet_demo', 'Farida', 'Anwar', 'AQAAAAIAAYagAAAAEG4Qq3tRG2sWdbGelGOFpKHkY58M4LlouI2pyEfINbGlyyRArS7eH6QA5GTv6/HBOg==',
     '00001000111', '00002000111', 'Semolina Street', N'سيمولينا ستريت', 'Heliopolis', 'Italian', 'Pasta',
     '12:00', '00:00', 35, 'stores/semolina-street.jpg', 'Fresh pasta, slow sauces and warm garlic bread.', N'باستا طازجة وصوصات على مهل وخبز بالثوم.'),
    ('partner_sokkarsweets_demo', 'Wael', 'Metwally', 'AQAAAAIAAYagAAAAEPrNQ41zSLgtkr4b8l7bU0uzSHZz4ToIeuLq1RTGYC5xnEXISWpkXqythT4gQYPnYQ==',
     '00001000112', '00002000112', 'Sokkar Sweets', N'حلويات سكر', 'Heliopolis', 'Egyptian', 'Desserts',
     '10:00', '02:00', 25, 'stores/sokkar-sweets.jpg', 'Konafa, basbousa and baklava made with real ghee.', N'كنافة وبسبوسة وبقلاوة بالسمن البلدي.');
DELETE s FROM @stores s WHERE NOT EXISTS (SELECT 1 FROM dbo.Zone z WHERE z.zone_name = s.zone_name)
    OR EXISTS (SELECT 1 FROM dbo.Users u WHERE u.username = s.username OR u.email = s.username + '@example.test');

INSERT INTO dbo.Users (first_name, last_name, username, password_hash, email, dob, account_status)
SELECT first_name, last_name, username, password_hash, username + '@example.test', '1990-01-15', 'Active' FROM @stores;
INSERT INTO dbo.User_Phone (user_id, phone) SELECT u.user_id, s.user_phone FROM @stores s JOIN dbo.Users u ON u.username = s.username;
INSERT INTO dbo.Partner (partner_id) SELECT u.user_id FROM @stores s JOIN dbo.Users u ON u.username = s.username;
INSERT INTO dbo.Business (name, name_ar, description, description_ar, image, opening_hour, closing_hour, expected_delivery_time, status, partner_id, zone_id)
SELECT s.name, s.name_ar, s.description, s.description_ar, s.image, s.opens, s.closes, s.minutes, 'Active', u.user_id, z.zone_id
FROM @stores s JOIN dbo.Users u ON u.username = s.username JOIN dbo.Zone z ON z.zone_name = s.zone_name;
INSERT INTO dbo.Business_Phone (business_id, phone)
SELECT b.business_id, s.store_phone FROM @stores s JOIN dbo.Users u ON u.username = s.username JOIN dbo.Business b ON b.partner_id = u.user_id;
INSERT INTO dbo.Restaurant (business_id, cuisine_type, food_category)
SELECT b.business_id, s.cuisine, s.food FROM @stores s JOIN dbo.Users u ON u.username = s.username JOIN dbo.Business b ON b.partner_id = u.user_id;

DECLARE @riders TABLE (username VARCHAR(30), first_name VARCHAR(30), last_name VARCHAR(30), password_hash VARCHAR(256), phone CHAR(11),
    zone_name VARCHAR(50), vehicle VARCHAR(30), plate VARCHAR(15), license VARCHAR(20));
INSERT INTO @riders VALUES
    ('rider_heliopolis1_demo', 'Karim', 'Fouad', 'AQAAAAIAAYagAAAAEM109qLsK3cVx69fq6AxK5+mV/SH4KeQOOH349vRJZBKPIqQE5bcmRWNjz/F6fUu3Q==',
     '00001000200', 'Heliopolis', 'Motorcycle', 'DEMO-H1', 'DEMO-LICENSE-H1'),
    ('rider_heliopolis2_demo', 'Nour', 'Sami', 'AQAAAAIAAYagAAAAEIEnpRpe1hqXb42dxQyfaUe6hl7PX4ew0D3akLDQVfkEDT2sneUMUiKxOjDfrMl0pQ==',
     '00001000201', 'Heliopolis', 'Motorcycle', 'DEMO-H2', 'DEMO-LICENSE-H2'),
    ('rider_zamalek_demo', 'Ziad', 'Hamdy', 'AQAAAAIAAYagAAAAEJ7ApZ5JlvmVqfAU/n0YPSDwwGIS7Aho8Rlg+XoKx0nAeEYzPbDj2EZJyV+9wosDBg==',
     '00001000202', 'Zamalek', 'Bicycle', 'DEMO-Z1', 'DEMO-LICENSE-Z1'),
    ('rider_newcairo_demo', 'Amr', 'Lamei', 'AQAAAAIAAYagAAAAEOm1iSH3tes7s0SMWJu/hl6eSL7DmypDPn4zAfanJyVc2sglzhYEedlUB2NXGEsLOA==',
     '00001000203', 'New Cairo', 'Motorcycle', 'DEMO-N1', 'DEMO-LICENSE-N1');
DELETE r FROM @riders r WHERE NOT EXISTS (SELECT 1 FROM dbo.Zone z WHERE z.zone_name = r.zone_name)
    OR EXISTS (SELECT 1 FROM dbo.Users u WHERE u.username = r.username OR u.email = r.username + '@example.test');
INSERT INTO dbo.Users (first_name, last_name, username, password_hash, email, dob, account_status)
SELECT first_name, last_name, username, password_hash, username + '@example.test', '1996-06-20', 'Active' FROM @riders;
INSERT INTO dbo.User_Phone (user_id, phone) SELECT u.user_id, r.phone FROM @riders r JOIN dbo.Users u ON u.username = r.username;
INSERT INTO dbo.Rider (rider_id, vehicle_type, plate_no, license_no, is_available, zone_id)
SELECT u.user_id, r.vehicle, r.plate, r.license, 1, z.zone_id
FROM @riders r JOIN dbo.Users u ON u.username = r.username JOIN dbo.Zone z ON z.zone_name = r.zone_name;

-- The first stores of the demo get a photo and Arabic text, unless their partner has renamed them.
DECLARE @first TABLE (username VARCHAR(30), name VARCHAR(100), name_ar NVARCHAR(100), image VARCHAR(100), description_ar NVARCHAR(255));
INSERT INTO @first VALUES
    ('partner_demo', 'Nile Kitchen', N'مطبخ النيل', 'stores/nile-kitchen.jpg', N'أكل شارع مصري وحواوشي مقرمش وأرز باللبن بيتي.'),
    ('user05_demo', 'Cairo Grill', N'كايرو جريل', 'stores/cairo-grill.jpg', N'بيتزا على الحجر وحلويات إيطالية في المعادي.'),
    ('user07_demo', 'Palm Table', N'بالم تيبل', 'stores/palm-table.jpg', N'سوشي طازج وشوربة ميسو وحلويات الماتشا.'),
    ('user10_demo', 'Garden Bites', N'جاردن بايتس', 'stores/garden-bites.jpg', N'كباب وكفتة على الفحم وعيش بلدي ساخن.'),
    ('user06_demo', 'Basil Pharmacy', N'صيدلية بازل', 'stores/basil-pharmacy.jpg', N'مستلزمات الصيدلية اليومية والعناية الشخصية في دجلة.'),
    ('user08_demo', 'Gezira Care Pharmacy', N'صيدلية جزيرة كير', 'stores/gezira-care-pharmacy.jpg', N'صيدلية الحي في الزمالك.'),
    ('user09_demo', 'Green Bakery', N'جرين بيكري', 'stores/green-bakery.jpg', N'معجنات مصرية وكيك السميد.'),
    ('user24_demo', 'City Desserts', N'سيتي ديزرتس', 'stores/city-desserts.jpg', N'كنافة تقليدية وحلويات الموسم.');
UPDATE b SET name_ar = f.name_ar, image = f.image, description_ar = f.description_ar
FROM dbo.Business b JOIN dbo.Users u ON u.user_id = b.partner_id JOIN @first f ON f.username = u.username AND f.name = b.name;

DECLARE @known TABLE (name VARCHAR(100), description VARCHAR(255), name_ar NVARCHAR(100), description_ar NVARCHAR(255), image VARCHAR(100));
INSERT INTO @known VALUES
    ('Koshary Large', 'Large koshary box', N'كشري كبير', N'علبة كشري كبيرة', 'food/koshary.jpg'),
    ('Koshary Small', 'Small koshary box', N'كشري صغير', N'علبة كشري صغيرة', 'food/koshary.jpg'),
    ('Rice Pudding', 'Creamy rice pudding', N'أرز باللبن', N'أرز باللبن كريمي', 'food/rice-pudding.jpg'),
    ('Feteer', 'Egyptian pastry', N'فطير', N'فطير مصري', 'food/feteer.jpg'),
    ('Hawawshi', 'Spiced meat bread', N'حواوشي', N'عيش محشو باللحم المتبل', 'food/hawawshi.jpg'),
    ('Margherita Pizza', 'Tomato and mozzarella', N'بيتزا مارجريتا', N'طماطم وموتزاريلا', 'food/margherita-pizza.jpg'),
    ('Pepperoni Pizza', 'Spicy pepperoni', N'بيتزا بيبروني', N'بيبروني حار', 'food/pepperoni-pizza.jpg'),
    ('Tiramisu', 'Italian dessert', N'تيراميسو', N'حلوى إيطالية', 'food/tiramisu.jpg'),
    ('Panadol Extra', 'Pain relief, 24 tablets', N'بنادول إكسترا', N'مسكن للألم، 24 قرصًا', 'food/tablets.jpg'),
    ('Vitamin C', '1000 mg, 30 tablets', N'فيتامين سي', N'1000 مجم، 30 قرصًا', 'food/vitamin-c.jpg'),
    ('Hand Sanitizer', '250 ml', N'معقم يدين', N'250 مل', 'food/sanitizer.jpg'),
    ('Face Mask', 'Box of 10', N'كمامة', N'علبة بها 10 كمامات', 'food/masks.jpg'),
    ('Salmon Roll', '8 pieces', N'سلمون رول', N'8 قطع', 'food/salmon-roll.jpg'),
    ('Miso Soup', 'Hot soup', N'شوربة ميسو', N'شوربة ساخنة', 'food/miso-soup.jpg'),
    ('Green Tea Ice Cream', '2 scoops', N'آيس كريم الشاي الأخضر', N'كرتان', 'food/green-tea-ice-cream.jpg'),
    ('Aspirin', '100 mg, 20 tablets', N'أسبرين', N'100 مجم، 20 قرصًا', 'food/tablets.jpg'),
    ('Basbousa', 'Semolina cake', N'بسبوسة', N'كيك السميد', 'food/basbousa.jpg'),
    ('Mixed Grill', 'Kofta, kebab and chicken', N'مشاوي مشكلة', N'كفتة وكباب ودجاج', 'food/mixed-grill.jpg'),
    ('Kofta Sandwich', 'Grilled kofta', N'ساندوتش كفتة', N'كفتة مشوية', 'food/kofta-sandwich.jpg'),
    ('Konafa', 'Cheese konafa', N'كنافة', N'كنافة بالجبنة', 'food/konafa.jpg');
UPDATE p SET name_ar = k.name_ar, image = k.image, description_ar = CASE WHEN p.description = k.description THEN k.description_ar END
FROM dbo.Product p JOIN @known k ON k.name = p.name
JOIN dbo.Business b ON b.business_id = p.business_id JOIN dbo.Users u ON u.user_id = b.partner_id JOIN @first f ON f.username = u.username;

DECLARE @dishes TABLE (store VARCHAR(100), category VARCHAR(50), name VARCHAR(100), name_ar NVARCHAR(100), price DECIMAL(10,2), discount DECIMAL(10,2),
    image VARCHAR(100), description VARCHAR(255), description_ar NVARCHAR(255));
INSERT INTO @dishes VALUES
    ('Nile Kitchen', 'Main Dishes', 'Molokhia with Chicken', N'ملوخية بالفراخ', 140, 0, 'food/molokhia-with-chicken.jpg',
     'Green molokhia with half a chicken and rice', N'ملوخية خضراء مع نصف فرخة وأرز'),
    ('Nile Kitchen', 'Main Dishes', 'Beef Fatta', N'فتة باللحمة', 165, 15, 'food/beef-fatta.jpg',
     'Rice, toasted bread, garlic and beef', N'أرز وخبز محمص وثوم ولحم'),
    ('Nile Kitchen', 'Main Dishes', 'Stuffed Vine Leaves', N'ورق عنب محشي', 75, 0, 'food/stuffed-vine-leaves.jpg',
     'Ten rolls of rice and herbs with lemon', N'عشر قطع محشوة بالأرز والأعشاب'),
    ('Nile Kitchen', 'Sides', 'Baladi Salad', N'سلطة بلدي', 20, 0, 'food/baladi-salad.jpg',
     'Tomato, cucumber, onion and parsley', N'طماطم وخيار وبصل وبقدونس'),
    ('Nile Kitchen', 'Drinks', 'Hibiscus Juice', N'عصير كركديه', 25, 0, 'food/hibiscus-juice.jpg',
     'Served cold', N'يقدم باردًا');
INSERT INTO @dishes VALUES
    ('Cairo Grill', 'Pizza', 'Four Cheese Pizza', N'بيتزا أربع أجبان', 165, 0, 'food/four-cheese-pizza.jpg',
     'Mozzarella, blue cheese, parmesan and ricotta', N'موتزاريلا وجبنة زرقاء وبارميزان وريكوتا'),
    ('Cairo Grill', 'Pizza', 'Vegetable Pizza', N'بيتزا خضار', 135, 0, 'food/vegetable-pizza.jpg',
     'Pepper, mushroom, olives and onion', N'فلفل ومشروم وزيتون وبصل'),
    ('Cairo Grill', 'Starters', 'Bruschetta', N'بروسكيتا', 60, 0, 'food/bruschetta.jpg',
     'Toasted bread with tomato and basil', N'خبز محمص بالطماطم والريحان'),
    ('Cairo Grill', 'Salads', 'Rocket Salad', N'سلطة جرجير', 85, 0, 'food/rocket-salad.jpg',
     'Rocket, parmesan and cherry tomato', N'جرجير وبارميزان وطماطم كرزية'),
    ('Cairo Grill', 'Drinks', 'Lemonade', N'ليموناضة', 45, 0, 'food/lemonade.jpg',
     'Fresh lemon over ice', N'ليمون طازج بالثلج');
INSERT INTO @dishes VALUES
    ('Palm Table', 'Sushi', 'California Roll', N'كاليفورنيا رول', 160, 0, 'food/california-roll.jpg',
     'Eight pieces with crab and avocado', N'ثماني قطع بالكابوريا والأفوكادو'),
    ('Palm Table', 'Sushi', 'Salmon Nigiri', N'نيجيري سلمون', 150, 0, 'food/salmon-nigiri.jpg',
     'Four pieces over sushi rice', N'أربع قطع على أرز السوشي'),
    ('Palm Table', 'Noodles', 'Chicken Ramen', N'رامن دجاج', 175, 20, 'food/chicken-ramen.jpg',
     'Noodles, chicken, egg and spring onion', N'نودلز ودجاج وبيض وبصل أخضر'),
    ('Palm Table', 'Starters', 'Shrimp Tempura', N'جمبري تمبورا', 190, 0, 'food/shrimp-tempura.jpg',
     'Six shrimp in light batter', N'ست حبات جمبري بطبقة خفيفة مقرمشة'),
    ('Palm Table', 'Starters', 'Edamame', N'إدامامي', 65, 0, 'food/edamame.jpg',
     'Steamed soy beans with sea salt', N'فول الصويا على البخار بملح البحر'),
    ('Palm Table', 'Drinks', 'Green Tea', N'شاي أخضر', 30, 0, 'food/green-tea.jpg',
     'Hot sencha', N'شاي سينشا ساخن');
INSERT INTO @dishes VALUES
    ('Garden Bites', 'Grill', 'Grilled Half Chicken', N'نصف فرخة مشوية', 150, 20, 'food/grilled-half-chicken.jpg',
     'Marinated overnight, grilled on charcoal', N'متبلة من الليل ومشوية على الفحم'),
    ('Garden Bites', 'Grill', 'Lamb Chops', N'ريش ضاني', 290, 0, 'food/lamb-chops.jpg',
     'Five chops with rosemary and salt', N'خمس قطع بالروزماري والملح'),
    ('Garden Bites', 'Grill', 'Kebab Skewers', N'أسياخ كباب', 210, 0, 'food/kebab-skewers.jpg',
     'Two beef skewers with grilled onion', N'سيخان من اللحم مع بصل مشوي'),
    ('Garden Bites', 'Starters', 'Baba Ghanoush', N'بابا غنوج', 40, 0, 'food/baba-ghanoush.jpg',
     'Smoked aubergine, tahini and lemon', N'باذنجان مدخن وطحينة وليمون'),
    ('Garden Bites', 'Sides', 'Vermicelli Rice', N'أرز بالشعرية', 30, 0, 'food/vermicelli-rice.jpg',
     'White rice with toasted vermicelli', N'أرز أبيض بالشعرية المحمصة'),
    ('Garden Bites', 'Sides', 'Baladi Bread', N'عيش بلدي', 10, 0, 'food/baladi-bread.jpg',
     'Three warm loaves', N'ثلاثة أرغفة ساخنة'),
    ('Garden Bites', 'Drinks', 'Lemon with Mint', N'ليمون نعناع', 35, 0, 'food/lemon-with-mint.jpg',
     'Blended with ice', N'مضروب بالثلج');
INSERT INTO @dishes VALUES
    ('Koshk El Foul', 'Foul', 'Foul with Olive Oil', N'فول بزيت الزيتون', 35, 0, 'food/foul-with-olive-oil.jpg',
     'Slow-cooked beans with cumin, lemon and olive oil', N'فول متبل بالكمون والليمون وزيت الزيتون'),
    ('Koshk El Foul', 'Foul', 'Foul with Tahini', N'فول بالطحينة', 40, 0, 'food/foul-with-tahini.jpg',
     'Creamy beans with tahini and parsley', N'فول كريمي بالطحينة والبقدونس'),
    ('Koshk El Foul', 'Foul', 'Alexandrian Foul', N'فول إسكندراني', 42, 0, 'food/alexandrian-foul.jpg',
     'Crushed beans with tomato, pepper and garlic', N'فول مهروس بالطماطم والفلفل والثوم'),
    ('Koshk El Foul', 'Taameya', 'Taameya Plate', N'طبق طعمية', 38, 6, 'food/taameya-plate.jpg',
     'Six crisp fava bean fritters with sesame', N'ست قطع طعمية مقرمشة بالسمسم'),
    ('Koshk El Foul', 'Taameya', 'Taameya Sandwich', N'ساندوتش طعمية', 22, 0, 'food/taameya-sandwich.jpg',
     'Taameya, salad and tahini in baladi bread', N'طعمية وسلطة وطحينة في عيش بلدي'),
    ('Koshk El Foul', 'Breakfast', 'Eggs with Pastirma', N'بيض بالبسطرمة', 65, 0, 'food/eggs-with-pastirma.jpg',
     'Two fried eggs with spiced cured beef', N'بيضتان مقليتان مع البسطرمة'),
    ('Koshk El Foul', 'Breakfast', 'White Cheese with Tomato', N'جبنة بيضاء بالطماطم', 30, 0, 'food/white-cheese-with-tomato.jpg',
     'White cheese, tomato and olive oil', N'جبنة بيضاء مع الطماطم وزيت الزيتون'),
    ('Koshk El Foul', 'Sides', 'Fried Aubergine', N'باذنجان مقلي', 28, 0, 'food/fried-aubergine.jpg',
     'Fried aubergine with garlic and vinegar', N'باذنجان مقلي بالثوم والخل'),
    ('Koshk El Foul', 'Drinks', 'Mint Tea', N'شاي بالنعناع', 15, 0, 'food/mint-tea.jpg',
     'Black tea with fresh mint', N'شاي أحمر بالنعناع الطازج');
INSERT INTO @dishes VALUES
    ('Patty Nine', 'Burgers', 'Classic Smash Burger', N'برجر سماش كلاسيك', 145, 0, 'food/classic-smash-burger.jpg',
     'Beef patty, cheddar, pickles and house sauce', N'لحم بقري وشيدر ومخلل وصوص خاص'),
    ('Patty Nine', 'Burgers', 'Double Cheeseburger', N'تشيز برجر دوبل', 185, 25, 'food/double-cheeseburger.jpg',
     'Two beef patties with double cheddar', N'قطعتا لحم مع طبقتين من الشيدر'),
    ('Patty Nine', 'Burgers', 'Mushroom Burger', N'برجر المشروم', 170, 0, 'food/mushroom-burger.jpg',
     'Beef patty with mushrooms and melted cheese', N'لحم بقري مع المشروم والجبنة الذائبة'),
    ('Patty Nine', 'Burgers', 'Crispy Chicken Burger', N'برجر دجاج مقرمش', 150, 0, 'food/crispy-chicken-burger.jpg',
     'Fried chicken breast, lettuce and mayonnaise', N'صدر دجاج مقلي وخس ومايونيز'),
    ('Patty Nine', 'Burgers', 'Veggie Burger', N'برجر نباتي', 130, 0, 'food/veggie-burger.jpg',
     'Bean patty, avocado and tomato', N'قرص فاصوليا وأفوكادو وطماطم'),
    ('Patty Nine', 'Sides', 'Fries', N'بطاطس مقلية', 45, 0, 'food/fries.jpg',
     'Thin, crisp and lightly salted', N'رفيعة ومقرمشة بقليل من الملح'),
    ('Patty Nine', 'Sides', 'Onion Rings', N'حلقات البصل', 55, 0, 'food/onion-rings.jpg',
     'Eight battered onion rings', N'ثماني حلقات بصل مقرمشة'),
    ('Patty Nine', 'Drinks', 'Chocolate Milkshake', N'ميلك شيك شوكولاتة', 75, 0, 'food/chocolate-milkshake.jpg',
     'Chocolate ice cream and whole milk', N'آيس كريم شوكولاتة وحليب كامل الدسم');
INSERT INTO @dishes VALUES
    ('Sham Corner', 'Shawarma', 'Chicken Shawarma Wrap', N'ساندوتش شاورما فراخ', 75, 0, 'food/chicken-shawarma-wrap.jpg',
     'Chicken shawarma, garlic sauce and pickles', N'شاورما فراخ وثومية ومخلل'),
    ('Sham Corner', 'Shawarma', 'Beef Shawarma Wrap', N'ساندوتش شاورما لحمة', 95, 0, 'food/beef-shawarma-wrap.jpg',
     'Beef shawarma, tahini and parsley', N'شاورما لحمة وطحينة وبقدونس'),
    ('Sham Corner', 'Shawarma', 'Shawarma Plate', N'طبق شاورما', 160, 20, 'food/shawarma-plate.jpg',
     'Sliced shawarma with fries, bread and garlic sauce', N'شرائح شاورما مع بطاطس وخبز وثومية'),
    ('Sham Corner', 'Grill', 'Shish Tawook', N'شيش طاووق', 170, 0, 'food/shish-tawook.jpg',
     'Two skewers of marinated grilled chicken', N'سيخان من الدجاج المتبل المشوي'),
    ('Sham Corner', 'Starters', 'Hummus', N'حمص', 50, 0, 'food/hummus.jpg',
     'Chickpeas, tahini, lemon and olive oil', N'حمص وطحينة وليمون وزيت زيتون'),
    ('Sham Corner', 'Starters', 'Kibbeh', N'كبة', 80, 0, 'food/kibbeh.jpg',
     'Four fried bulgur shells filled with minced beef', N'أربع قطع كبة مقلية محشوة باللحم المفروم'),
    ('Sham Corner', 'Salads', 'Fattoush', N'فتوش', 60, 0, 'food/fattoush.jpg',
     'Crisp vegetables, toasted bread and sumac', N'خضار طازجة وخبز محمص وسماق'),
    ('Sham Corner', 'Salads', 'Tabbouleh', N'تبولة', 55, 0, 'food/tabbouleh.jpg',
     'Parsley, tomato, bulgur and lemon', N'بقدونس وطماطم وبرغل وليمون'),
    ('Sham Corner', 'Drinks', 'Ayran', N'عيران', 25, 0, 'food/ayran.jpg',
     'Cold salted yogurt drink', N'مشروب زبادي بارد مملح');
INSERT INTO @dishes VALUES
    ('Masala Lane', 'Curry', 'Butter Chicken', N'دجاج بالزبدة', 195, 0, 'food/butter-chicken.jpg',
     'Chicken in a mild tomato and butter sauce', N'دجاج في صوص طماطم وزبدة خفيف'),
    ('Masala Lane', 'Curry', 'Chicken Tikka Masala', N'دجاج تيكا ماسالا', 190, 20, 'food/chicken-tikka-masala.jpg',
     'Grilled chicken in spiced masala sauce', N'دجاج مشوي في صوص ماسالا متبل'),
    ('Masala Lane', 'Curry', 'Palak Paneer', N'بالاك بانير', 155, 0, 'food/palak-paneer.jpg',
     'Soft cheese in spinach sauce', N'جبنة طرية في صوص السبانخ'),
    ('Masala Lane', 'Curry', 'Chana Masala', N'حمص ماسالا', 120, 0, 'food/chana-masala.jpg',
     'Chickpeas with ginger, tomato and spices', N'حمص بالزنجبيل والطماطم والتوابل'),
    ('Masala Lane', 'Rice', 'Chicken Biryani', N'برياني دجاج', 180, 0, 'food/chicken-biryani.jpg',
     'Basmati rice with chicken and saffron', N'أرز بسمتي مع الدجاج والزعفران'),
    ('Masala Lane', 'Starters', 'Vegetable Samosas', N'سمبوسة خضار', 60, 0, 'food/vegetable-samosas.jpg',
     'Three pastries with potato and peas', N'ثلاث قطع محشوة بالبطاطس والبسلة'),
    ('Masala Lane', 'Sides', 'Garlic Naan', N'خبز نان بالثوم', 35, 0, 'food/garlic-naan.jpg',
     'Tandoor bread with garlic butter', N'خبز تندور بزبدة الثوم'),
    ('Masala Lane', 'Desserts', 'Gulab Jamun', N'جولاب جامون', 65, 0, 'food/gulab-jamun.jpg',
     'Three milk dumplings in warm syrup', N'ثلاث كرات حليب في شربات دافئ'),
    ('Masala Lane', 'Drinks', 'Mango Lassi', N'لاسي مانجو', 55, 0, 'food/mango-lassi.jpg',
     'Yogurt blended with sweet mango', N'زبادي مخفوق مع المانجو');
INSERT INTO @dishes VALUES
    ('Island Coffee & Bakes', 'Breakfast', 'Shakshuka', N'شكشوكة', 95, 0, 'food/shakshuka.jpg',
     'Two eggs baked in tomato and pepper sauce', N'بيضتان في صوص الطماطم والفلفل'),
    ('Island Coffee & Bakes', 'Breakfast', 'Avocado Toast', N'توست أفوكادو', 120, 0, 'food/avocado-toast.jpg',
     'Sourdough, avocado and a soft egg', N'خبز ساوردو وأفوكادو وبيضة طرية'),
    ('Island Coffee & Bakes', 'Breakfast', 'Berry Pancakes', N'بان كيك بالتوت', 110, 0, 'food/berry-pancakes.jpg',
     'Three pancakes with berries and syrup', N'ثلاث قطع بان كيك بالتوت والشراب'),
    ('Island Coffee & Bakes', 'Breakfast', 'Granola Bowl', N'جرانولا بالزبادي', 90, 0, 'food/granola-bowl.jpg',
     'Yogurt, granola, honey and fruit', N'زبادي وجرانولا وعسل وفواكه'),
    ('Island Coffee & Bakes', 'Bakery', 'Butter Croissant', N'كرواسون بالزبدة', 45, 0, 'food/butter-croissant.jpg',
     'Baked every morning', N'يخبز طازجًا كل صباح'),
    ('Island Coffee & Bakes', 'Bakery', 'Cinnamon Roll', N'لفائف القرفة', 60, 10, 'food/cinnamon-roll.jpg',
     'Soft roll with cream cheese icing', N'لفافة طرية بكريمة الجبن'),
    ('Island Coffee & Bakes', 'Desserts', 'Baked Cheesecake', N'تشيز كيك', 95, 0, 'food/baked-cheesecake.jpg',
     'Creamy slice with berry sauce', N'قطعة كريمية بصوص التوت'),
    ('Island Coffee & Bakes', 'Drinks', 'Cappuccino', N'كابتشينو', 65, 0, 'food/cappuccino.jpg',
     'Double espresso and foamed milk', N'إسبريسو دوبل وحليب مرغي'),
    ('Island Coffee & Bakes', 'Drinks', 'Iced Latte', N'آيس لاتيه', 75, 0, 'food/iced-latte.jpg',
     'Espresso, cold milk and ice', N'إسبريسو وحليب بارد وثلج');
INSERT INTO @dishes VALUES
    ('Wok Lantern', 'Noodles', 'Beef Noodles', N'نودلز باللحم', 175, 0, 'food/beef-noodles.jpg',
     'Wok-fried noodles with beef and spring onion', N'نودلز مقلية باللحم والبصل الأخضر'),
    ('Wok Lantern', 'Noodles', 'Vegetable Noodles', N'نودلز بالخضار', 130, 0, 'food/vegetable-noodles.jpg',
     'Noodles with pepper, carrot and cabbage', N'نودلز بالفلفل والجزر والكرنب'),
    ('Wok Lantern', 'Rice', 'Egg Fried Rice', N'أرز مقلي بالبيض', 85, 0, 'food/egg-fried-rice.jpg',
     'Rice with egg, peas and soy sauce', N'أرز بالبيض والبسلة وصوص الصويا'),
    ('Wok Lantern', 'Main Dishes', 'Kung Pao Chicken', N'دجاج كونج باو', 185, 0, 'food/kung-pao-chicken.jpg',
     'Chicken with peanuts and dried chili', N'دجاج بالفول السوداني والفلفل الحار'),
    ('Wok Lantern', 'Main Dishes', 'Sweet and Sour Chicken', N'دجاج حلو وحامض', 180, 25, 'food/sweet-and-sour-chicken.jpg',
     'Crisp chicken with pineapple and pepper', N'دجاج مقرمش بالأناناس والفلفل'),
    ('Wok Lantern', 'Starters', 'Steamed Dumplings', N'دامبلينج على البخار', 110, 0, 'food/steamed-dumplings.jpg',
     'Six chicken dumplings with soy dip', N'ست قطع محشوة بالدجاج مع صوص الصويا'),
    ('Wok Lantern', 'Starters', 'Spring Rolls', N'سبرينج رول', 70, 0, 'food/spring-rolls.jpg',
     'Four crisp vegetable rolls', N'أربع لفائف خضار مقرمشة'),
    ('Wok Lantern', 'Soups', 'Hot and Sour Soup', N'شوربة حارة وحامضة', 75, 0, 'food/hot-and-sour-soup.jpg',
     'Mushroom, tofu and egg in a peppery broth', N'مشروم وتوفو وبيض في مرق بالفلفل'),
    ('Wok Lantern', 'Drinks', 'Jasmine Tea', N'شاي الياسمين', 30, 0, 'food/jasmine-tea.jpg',
     'A pot for two', N'براد يكفي شخصين');
INSERT INTO @dishes VALUES
    ('Crisp Coop', 'Chicken', 'Fried Chicken Bucket', N'باكت دجاج مقلي', 320, 40, 'food/fried-chicken-bucket.jpg',
     'Eight pieces, enough for three', N'ثماني قطع تكفي ثلاثة أشخاص'),
    ('Crisp Coop', 'Chicken', 'Chicken Tenders', N'أصابع دجاج', 140, 0, 'food/chicken-tenders.jpg',
     'Five strips with honey mustard', N'خمس قطع مع صوص المسطردة بالعسل'),
    ('Crisp Coop', 'Chicken', 'Hot Wings', N'أجنحة حارة', 130, 0, 'food/hot-wings.jpg',
     'Eight wings in hot sauce', N'ثمانية أجنحة بالصوص الحار'),
    ('Crisp Coop', 'Sandwiches', 'Crispy Chicken Sandwich', N'ساندوتش دجاج مقرمش', 125, 0, 'food/crispy-chicken-sandwich.jpg',
     'Fried chicken, slaw and pickles', N'دجاج مقلي وكول سلو ومخلل'),
    ('Crisp Coop', 'Sandwiches', 'Chicken Wrap', N'راب دجاج', 110, 0, 'food/chicken-wrap.jpg',
     'Chicken strips, lettuce and ranch', N'شرائح دجاج وخس وصوص الرانش'),
    ('Crisp Coop', 'Sides', 'Cheese Fries', N'بطاطس بالجبنة', 70, 0, 'food/cheese-fries.jpg',
     'Fries under warm cheese sauce', N'بطاطس مقلية بصوص الجبنة الدافئ'),
    ('Crisp Coop', 'Sides', 'Coleslaw', N'كول سلو', 35, 0, 'food/coleslaw.jpg',
     'Cabbage, carrot and light mayonnaise', N'كرنب وجزر ومايونيز خفيف'),
    ('Crisp Coop', 'Sides', 'Corn on the Cob', N'ذرة مشوية', 40, 0, 'food/corn-on-the-cob.jpg',
     'Grilled corn with butter', N'كوز ذرة مشوي بالزبدة'),
    ('Crisp Coop', 'Drinks', 'Lemon Mint Cooler', N'ليمون بالنعناع', 45, 0, 'food/lemon-mint-cooler.jpg',
     'Iced lemon juice with fresh mint', N'عصير ليمون مثلج بالنعناع');
INSERT INTO @dishes VALUES
    ('Leaf & Lentil', 'Salads', 'Greek Salad', N'سلطة يونانية', 110, 0, 'food/greek-salad.jpg',
     'Tomato, cucumber, olives and feta', N'طماطم وخيار وزيتون وجبنة فيتا'),
    ('Leaf & Lentil', 'Salads', 'Chicken Caesar Salad', N'سلطة سيزر بالدجاج', 145, 15, 'food/chicken-caesar-salad.jpg',
     'Romaine, grilled chicken and parmesan', N'خس روماني ودجاج مشوي وبارميزان'),
    ('Leaf & Lentil', 'Salads', 'Quinoa Salad', N'سلطة كينوا', 135, 0, 'food/quinoa-salad.jpg',
     'Quinoa, chickpeas, herbs and lemon', N'كينوا وحمص وأعشاب وليمون'),
    ('Leaf & Lentil', 'Bowls', 'Salmon Bowl', N'طبق السلمون', 230, 0, 'food/salmon-bowl.jpg',
     'Salmon, rice, avocado and cucumber', N'سلمون وأرز وأفوكادو وخيار'),
    ('Leaf & Lentil', 'Bowls', 'Falafel Bowl', N'طبق الفلافل', 125, 0, 'food/falafel-bowl.jpg',
     'Falafel, hummus, grains and greens', N'فلافل وحمص وحبوب وخضار'),
    ('Leaf & Lentil', 'Soups', 'Lentil Soup', N'شوربة عدس', 60, 0, 'food/lentil-soup.jpg',
     'Red lentils with cumin and lemon', N'عدس أصفر بالكمون والليمون'),
    ('Leaf & Lentil', 'Desserts', 'Fruit Salad', N'سلطة فواكه', 70, 0, 'food/fruit-salad.jpg',
     'Fruit of the season, cut to order', N'فواكه الموسم مقطعة عند الطلب'),
    ('Leaf & Lentil', 'Drinks', 'Green Smoothie', N'سموذي أخضر', 80, 0, 'food/green-smoothie.jpg',
     'Spinach, apple, banana and ginger', N'سبانخ وتفاح وموز وزنجبيل'),
    ('Leaf & Lentil', 'Drinks', 'Fresh Orange Juice', N'عصير برتقال طازج', 50, 0, 'food/fresh-orange-juice.jpg',
     'Pressed when you order', N'يعصر عند الطلب');
INSERT INTO @dishes VALUES
    ('Korba Feteer', 'Feteer', 'Plain Feteer Meshaltet', N'فطير مشلتت سادة', 90, 0, 'food/plain-feteer-meshaltet.jpg',
     'Flaky layers baked with butter', N'طبقات هشة مخبوزة بالزبدة'),
    ('Korba Feteer', 'Feteer', 'Cheese Feteer', N'فطير بالجبنة', 130, 0, 'food/cheese-feteer.jpg',
     'Filled with mozzarella and white cheese', N'محشو بالموتزاريلا والجبنة البيضاء'),
    ('Korba Feteer', 'Feteer', 'Sausage Feteer', N'فطير بالسجق', 160, 20, 'food/sausage-feteer.jpg',
     'Egyptian sausage, pepper and olives', N'سجق مصري وفلفل وزيتون'),
    ('Korba Feteer', 'Feteer', 'Minced Beef Feteer', N'فطير باللحم المفروم', 170, 0, 'food/minced-beef-feteer.jpg',
     'Spiced minced beef and onion', N'لحم مفروم متبل وبصل'),
    ('Korba Feteer', 'Desserts', 'Honey and Cream Feteer', N'فطير بالعسل والقشطة', 130, 0, 'food/honey-and-cream-feteer.jpg',
     'Hot feteer with honey and thick cream', N'فطير ساخن بالعسل والقشطة'),
    ('Korba Feteer', 'Desserts', 'Chocolate Feteer', N'فطير بالشوكولاتة', 140, 0, 'food/chocolate-feteer.jpg',
     'Folded around melted chocolate', N'محشو بالشوكولاتة الذائبة'),
    ('Korba Feteer', 'Sides', 'Egyptian Pickles', N'طرشي بلدي', 20, 0, 'food/egyptian-pickles.jpg',
     'Carrot, turnip, cucumber and chili', N'جزر ولفت وخيار وفلفل'),
    ('Korba Feteer', 'Sides', 'Black Honey and Tahini', N'عسل أسود بالطحينة', 35, 0, 'food/black-honey-and-tahini.jpg',
     'Sugar cane molasses swirled with tahini', N'عسل قصب مع الطحينة'),
    ('Korba Feteer', 'Drinks', 'Black Tea', N'شاي أحمر', 15, 0, 'food/black-tea.jpg',
     'Strong tea, sugar on the side', N'شاي ثقيل والسكر على الجانب');
INSERT INTO @dishes VALUES
    ('Bahr Grill', 'Seafood', 'Grilled Sea Bass', N'قاروص مشوي', 290, 0, 'food/grilled-sea-bass.jpg',
     'Whole fish with garlic, cumin and lemon', N'سمكة كاملة بالثوم والكمون والليمون'),
    ('Bahr Grill', 'Seafood', 'Grilled Shrimp', N'جمبري مشوي', 320, 40, 'food/grilled-shrimp.jpg',
     'Ten large shrimp off the charcoal', N'عشر حبات جمبري كبيرة على الفحم'),
    ('Bahr Grill', 'Seafood', 'Fried Calamari', N'كاليماري مقلي', 210, 0, 'food/fried-calamari.jpg',
     'Crisp rings with lemon and tartar sauce', N'حلقات مقرمشة مع الليمون وصوص التارتار'),
    ('Bahr Grill', 'Seafood', 'Fried Fish Fillet', N'فيليه سمك مقلي', 190, 0, 'food/fried-fish-fillet.jpg',
     'Two fillets with fries', N'قطعتان من الفيليه مع البطاطس'),
    ('Bahr Grill', 'Seafood', 'Mussels in Tomato Sauce', N'بلح البحر بالصلصة', 170, 0, 'food/mussels-in-tomato-sauce.jpg',
     'Mussels with garlic, tomato and chili', N'بلح البحر بالثوم والطماطم والفلفل'),
    ('Bahr Grill', 'Soups', 'Seafood Soup', N'شوربة سي فود', 140, 0, 'food/seafood-soup.jpg',
     'Shrimp, calamari and fish in a light broth', N'جمبري وكاليماري وسمك في مرق خفيف'),
    ('Bahr Grill', 'Sides', 'Sayadeya Rice', N'أرز صيادية', 60, 0, 'food/sayadeya-rice.jpg',
     'Brown rice with caramelized onion', N'أرز بني بالبصل المكرمل'),
    ('Bahr Grill', 'Sides', 'Tahini Salad', N'سلطة طحينة', 25, 0, 'food/tahini-salad.jpg',
     'Tahini, lemon, garlic and cumin', N'طحينة وليمون وثوم وكمون');
INSERT INTO @dishes VALUES
    ('Semolina Street', 'Pasta', 'Spaghetti Bolognese', N'سباجيتي بولونيز', 165, 0, 'food/spaghetti-bolognese.jpg',
     'Slow-cooked beef and tomato sauce', N'صوص لحم وطماطم على نار هادئة'),
    ('Semolina Street', 'Pasta', 'Penne Arrabbiata', N'بيني أرابياتا', 130, 0, 'food/penne-arrabbiata.jpg',
     'Tomato, garlic and red chili', N'طماطم وثوم وفلفل أحمر حار'),
    ('Semolina Street', 'Pasta', 'Fettuccine Alfredo', N'فيتوتشيني ألفريدو', 160, 0, 'food/fettuccine-alfredo.jpg',
     'Cream, parmesan and mushrooms', N'كريمة وبارميزان ومشروم'),
    ('Semolina Street', 'Pasta', 'Lasagna', N'لازانيا', 180, 20, 'food/lasagna.jpg',
     'Layers of pasta, beef and bechamel', N'طبقات باستا ولحم وبشاميل'),
    ('Semolina Street', 'Pasta', 'Pesto Pasta', N'باستا بيستو', 155, 0, 'food/pesto-pasta.jpg',
     'Basil, parmesan and pine nuts', N'ريحان وبارميزان وصنوبر'),
    ('Semolina Street', 'Pasta', 'Shrimp Linguine', N'لينجويني بالجمبري', 240, 0, 'food/shrimp-linguine.jpg',
     'Shrimp, garlic, lemon and olive oil', N'جمبري وثوم وليمون وزيت زيتون'),
    ('Semolina Street', 'Salads', 'Caprese Salad', N'سلطة كابريزي', 110, 0, 'food/caprese-salad.jpg',
     'Tomato, fresh mozzarella and basil', N'طماطم وموتزاريلا طازجة وريحان'),
    ('Semolina Street', 'Sides', 'Garlic Bread', N'خبز بالثوم', 45, 0, 'food/garlic-bread.jpg',
     'Four toasted slices with butter', N'أربع شرائح محمصة بالزبدة'),
    ('Semolina Street', 'Desserts', 'Panna Cotta', N'بانا كوتا', 75, 0, 'food/panna-cotta.jpg',
     'Set vanilla cream with berry sauce', N'كريمة الفانيليا بصوص التوت');
INSERT INTO @dishes VALUES
    ('Sokkar Sweets', 'Desserts', 'Basbousa with Almonds', N'بسبوسة باللوز', 60, 0, 'food/basbousa-with-almonds.jpg',
     'Semolina cake soaked in syrup', N'كيك السميد بالشربات'),
    ('Sokkar Sweets', 'Desserts', 'Konafa Nests', N'كنافة عش البلبل', 85, 10, 'food/konafa-nests.jpg',
     'Four crisp pastry nests filled with pistachio', N'أربع قطع كنافة مقرمشة محشوة بالفستق'),
    ('Sokkar Sweets', 'Desserts', 'Baklava', N'بقلاوة', 95, 0, 'food/baklava.jpg',
     'Six pieces with pistachio', N'ست قطع بالفستق'),
    ('Sokkar Sweets', 'Desserts', 'Pistachio Fingers', N'أصابع الفستق', 70, 0, 'food/pistachio-fingers.jpg',
     'Six thin pastry rolls filled with pistachio', N'ست أصابع رقيقة محشوة بالفستق'),
    ('Sokkar Sweets', 'Desserts', 'Om Ali', N'أم علي', 80, 0, 'food/om-ali.jpg',
     'Warm pastry pudding with milk and nuts', N'رقاق دافئ بالحليب والمكسرات'),
    ('Sokkar Sweets', 'Desserts', 'Loqmet El Qadi', N'لقمة القاضي', 50, 0, 'food/loqmet-el-qadi.jpg',
     'Crisp dough balls in syrup', N'كرات مقرمشة بالشربات'),
    ('Sokkar Sweets', 'Desserts', 'Kahk', N'كحك بالسكر', 65, 0, 'food/kahk.jpg',
     'Ghee cookies dusted with powdered sugar', N'كحك بالسمن مغطى بالسكر الناعم'),
    ('Sokkar Sweets', 'Drinks', 'Hibiscus Drink', N'كركديه', 30, 0, 'food/hibiscus-drink.jpg',
     'Cold hibiscus with a little sugar', N'كركديه بارد بقليل من السكر');

INSERT INTO dbo.Product (name, name_ar, description, description_ar, category, price, discount_amount, stock, is_available, business_id, image)
SELECT d.name, d.name_ar, d.description, d.description_ar, d.category, d.price, d.discount, 40, 1, b.business_id, d.image
FROM @dishes d JOIN dbo.Business b ON b.name = d.store JOIN dbo.Users u ON u.user_id = b.partner_id
WHERE (EXISTS (SELECT 1 FROM @stores s WHERE s.username = u.username) OR EXISTS (SELECT 1 FROM @first f WHERE f.username = u.username))
  AND NOT EXISTS (SELECT 1 FROM dbo.Product p WHERE p.business_id = b.business_id AND p.name = d.name);
