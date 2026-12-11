CREATE TABLE `geo_countries` (
  `id` int NOT NULL AUTO_INCREMENT,
  `iso2` char(2) NOT NULL,
  `iso3` char(3) NOT NULL,
  `name` varchar(80) NOT NULL,
  `capital` varchar(50) DEFAULT NULL,
  `telcode` varchar(30) DEFAULT NULL,
  `currency` varchar(30) DEFAULT NULL,
  `continent` char(2) DEFAULT NULL,
  `region` varchar(50) DEFAULT NULL,
  `subregion` varchar(50) DEFAULT NULL,
  PRIMARY KEY (`id`),
  KEY `iso2` (`iso2`),
  KEY `iso3` (`iso3`),
  KEY `telcode` (`telcode`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
