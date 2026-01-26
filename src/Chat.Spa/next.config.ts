import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // We deploy the frontend as a static SPA behind Nginx (docker-compose),
  // which also reverse-proxies /api and /hubs to the backend for cookie auth + SignalR.
  output: "export",
};

export default nextConfig;
